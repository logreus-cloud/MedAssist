using MedAssist.Data;
using MedAssist.Data.Repositories;

namespace MedAssist.App.Services;

/// <summary>Предоставляет лениво инициализированную базу данных и репозитории.</summary>
public interface IAppDatabase
{
    Task<MedAssistDatabase> GetAsync();

    Task<MemberRepository> MembersAsync();

    Task<MedEventRepository> EventsAsync();

    Task<AttachmentRepository> AttachmentsAsync();

    Task<LabResultRepository> LabResultsAsync();

    Task<PrescriptionRepository> PrescriptionsAsync();

    Task<ClinicCacheRepository> ClinicCacheAsync();
}
