using AI_Powered_Ticketing_and_Support_System_Backend.Feature.Base.Model;
using AI_Powered_Ticketing_and_Support_System_Backend.Feature.Tickets.Model;

namespace AI_Powered_Ticketing_and_Support_System_Backend.Feature.Tickets.DTO
{
    public class TicketDashboardDTO
    {
        public PagedResult<TicketDto>  Tickets { get; set; }

        public TicketStatusCounts TicketStatusCounts { get; set; }
    }
}
