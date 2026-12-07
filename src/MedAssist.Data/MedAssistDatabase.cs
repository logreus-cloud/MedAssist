using System.Collections.Concurrent;
using MedAssist.Data.Rows;
using SQLite;

namespace MedAssist.Data;

public sealed class MedAssistDatabase : IAsyncDisposable
{
    // sqlite-net кэширует соединения по пути без учёта ключа: два открытых экземпляра на один файл
    // позволили бы второму читать данные без проверки ключа. Поэтому один файл — один открытый экземпляр.
    private static readonly ConcurrentDictionary<string, byte> OpenPaths = new(StringComparer.OrdinalIgnoreCase);

    private readonly SQLiteAsyncConnection _connection;
    private readonly string _fullPath;
    private int _disposed;

    public MedAssistDatabase(string dbPath, string encryptionKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dbPath);
        if (string.IsNullOrWhiteSpace(encryptionKey))
        {
            throw new ArgumentException("Ключ шифрования не может быть пустым", nameof(encryptionKey));
        }

        _fullPath = Path.GetFullPath(dbPath);
        string? directory = Path.GetDirectoryName(_fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        if (!OpenPaths.TryAdd(_fullPath, 0))
        {
            throw new InvalidOperationException("База данных уже открыта другим экземпляром");
        }

        var options = new SQLiteConnectionString(_fullPath, storeDateTimeAsTicks: true, key: encryptionKey);
        _connection = new SQLiteAsyncConnection(options);
    }

    internal SQLiteAsyncConnection Connection
    {
        get
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
            return _connection;
        }
    }

    public async Task InitializeAsync()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        await _connection.CreateTableAsync<MemberRow>();
        await _connection.CreateTableAsync<MedEventRow>();
        await _connection.CreateTableAsync<AttachmentRow>();
        await _connection.CreateTableAsync<LabResultRow>();
        await _connection.CreateTableAsync<PrescriptionRow>();
        await _connection.CreateTableAsync<ClinicCacheRow>();
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        try
        {
            await _connection.CloseAsync();
        }
        finally
        {
            OpenPaths.TryRemove(_fullPath, out _);
        }
    }
}
