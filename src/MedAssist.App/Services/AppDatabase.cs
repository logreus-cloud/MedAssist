using System.Diagnostics;
using System.Security.Cryptography;
using MedAssist.Data;
using MedAssist.Data.Repositories;
using Microsoft.Maui.Storage;

namespace MedAssist.App.Services;

/// <summary>Лениво открывает зашифрованную SQLite-базу с ключом из SecureStorage.</summary>
public sealed class AppDatabase : IAppDatabase
{
    private const string DbFileName = "medassist.db3";
    private const string DbKeyName = "db_key_v1";
    private const int KeyLengthBytes = 32;

    private readonly SemaphoreSlim _initLock = new(1, 1);
    private volatile MedAssistDatabase? _database;

    public async Task<MedAssistDatabase> GetAsync()
    {
        if (_database is MedAssistDatabase existing)
            return existing;

        await _initLock.WaitAsync();
        try
        {
            if (_database is MedAssistDatabase initialized)
                return initialized;

            string dbPath = Path.Combine(FileSystem.AppDataDirectory, DbFileName);
            string key = await GetOrCreateKeyAsync(dbPath);
            var db = new MedAssistDatabase(dbPath, key);
            try
            {
                await db.InitializeAsync();
            }
            catch
            {
                await DisposeQuietlyAsync(db);
                throw;
            }

            _database = db;
            return db;
        }
        finally
        {
            _initLock.Release();
        }
    }

    public async Task<MemberRepository> MembersAsync() => new(await GetAsync());

    public async Task<MedEventRepository> EventsAsync() => new(await GetAsync());

    public async Task<AttachmentRepository> AttachmentsAsync() => new(await GetAsync());

    public async Task<LabResultRepository> LabResultsAsync() => new(await GetAsync());

    public async Task<PrescriptionRepository> PrescriptionsAsync() => new(await GetAsync());

    public async Task<ClinicCacheRepository> ClinicCacheAsync() => new(await GetAsync());

    private static async Task<string> GetOrCreateKeyAsync(string dbPath)
    {
        string? existing;
        try
        {
            existing = await SecureStorage.Default.GetAsync(DbKeyName);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Ошибка доступа к SecureStorage для ключа БД: {ex}");
            throw new InvalidOperationException("Не удалось открыть защищённое хранилище для ключа базы данных", ex);
        }

        if (!string.IsNullOrWhiteSpace(existing))
            return existing;

        // Файл есть, а ключа нет (например, база перенесена с другого устройства): новый ключ её не откроет,
        // а молча создать пустую базу поверх значит потерять данные. Пусть пользователь решит сам.
        if (File.Exists(dbPath))
            throw new InvalidOperationException(
                "Ключ шифрования медкнижки не найден, сохранённые данные открыть нельзя. Переустановите приложение, чтобы начать заново.");

        try
        {
            byte[] keyBytes = RandomNumberGenerator.GetBytes(KeyLengthBytes);
            string generated = Convert.ToBase64String(keyBytes);
            await SecureStorage.Default.SetAsync(DbKeyName, generated);
            return generated;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Ошибка доступа к SecureStorage для ключа БД: {ex}");
            throw new InvalidOperationException(
                "Не удалось открыть защищённое хранилище для ключа базы данных",
                ex);
        }
    }

    private static async Task DisposeQuietlyAsync(MedAssistDatabase db)
    {
        try
        {
            await db.DisposeAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Ошибка освобождения незавершённого подключения БД: {ex}");
        }
    }
}
