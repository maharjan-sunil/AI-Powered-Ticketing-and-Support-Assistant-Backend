namespace AI_Powered_Ticketing_and_Support_System_Backend.Feature.Tickets.Model
{
    public class TicketStatusCounts
    {
        public int OpenTicketCount { get; set; }
        public int InProgressTicketCount { get; set; }

        public int ResolvedTicketCount { get; set; }

        public int ClosedTicketCount { get; set; }

        public int TotalTicketCount { get; set; }
    }
}
