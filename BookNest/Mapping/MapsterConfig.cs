using BookNest.DTOs;
using BookNest.DTOs.StaffDTOs;
using BookNest.Models;
using Mapster;

namespace BookNest.Mappings
{
    // Mapster matches properties by name. These are the only places where the model
    // and the DTO use different names. Called once from Program.cs.
    public static class MapsterConfig
    {
        public static void Register()
        {
            // User has UserId, the DTOs have Id
            TypeAdapterConfig<User, StaffAccountRowDTO>.NewConfig().Map(d => d.Id, s => s.UserId);
            TypeAdapterConfig<User, PendingRegistrationDTO>.NewConfig().Map(d => d.Id, s => s.UserId);
            TypeAdapterConfig<MemberOverview, StaffMemberDTO>.NewConfig().Map(d => d.Id, s => s.UserId);

            // Loan has BookId / UserId / MemberName, the DTOs have Id / MemberId / Member
            TypeAdapterConfig<Loan, BorrowedRowDTO>.NewConfig().Map(d => d.Id, s => s.BookId);
            TypeAdapterConfig<Loan, HistoryRowDTO>.NewConfig().Map(d => d.Id, s => s.BookId);
            TypeAdapterConfig<Loan, StaffLoanRowDTO>.NewConfig()
                .Map(d => d.Id, s => s.BookId)
                .Map(d => d.MemberId, s => s.UserId)
                .Map(d => d.Member, s => s.MemberName);
            TypeAdapterConfig<Loan, ActiveLoanReportDTO>.NewConfig().Map(d => d.Member, s => s.MemberName);
            TypeAdapterConfig<Loan, OverdueReportDTO>.NewConfig().Map(d => d.Member, s => s.MemberName);

            // Reservation has ReservationId, the DTO has Id
            TypeAdapterConfig<Reservation, HoldRowDTO>.NewConfig().Map(d => d.Id, s => s.ReservationId);
        }
    }
}