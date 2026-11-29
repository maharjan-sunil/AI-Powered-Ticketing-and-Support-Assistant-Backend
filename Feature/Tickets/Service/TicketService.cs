using AI_Powered_Ticketing_and_Support_System.Data;
using AI_Powered_Ticketing_and_Support_System.Feature.CategoryService.Model;
using AI_Powered_Ticketing_and_Support_System.Feature.TicketService.Interface;
using AI_Powered_Ticketing_and_Support_System.Feature.TicketService.Model;
using AI_Powered_Ticketing_and_Support_System.Feature.UserService.Model;
using AI_Powered_Ticketing_and_Support_System_Backend.Events;
using AI_Powered_Ticketing_and_Support_System_Backend.Feature.Base;
using AI_Powered_Ticketing_and_Support_System_Backend.Feature.Base.Model;
using AI_Powered_Ticketing_and_Support_System_Backend.Feature.Tickets.DTO;
using AI_Powered_Ticketing_and_Support_System_Backend.Feature.Tickets.Model;
using AI_Powered_Ticketing_and_Support_System_Backend.Infrastructure.Kafka.Producers;
using AI_Powered_Ticketing_and_Support_System_Backend.Middleware;
using Azure.Core;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Amqp.Framing;
using Microsoft.EntityFrameworkCore;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using UserService.API.Security;

namespace AI_Powered_Ticketing_and_Support_System.Feature.TicketService.Service
{
    public class TicketService : ITicketService
    {

        private readonly ApplicationDbContext _context;
        private readonly ILogger<TicketService> _logger;
        private readonly ICurrentUserService _currentUserService;

        private readonly TicketAiService _ticketAiService;
        //  private readonly AzureKey _key;

        private readonly ITicketCreatedProducer _producer;

        public TicketService(ApplicationDbContext context,
            ILogger<TicketService> logger,
            TicketAiService ticketAiService,
            ICurrentUserService currentUserService,
            ITicketCreatedProducer producer
            )
        {
            _context = context;
            //    _key = key;
            _logger = logger;
            _ticketAiService = ticketAiService;
            _currentUserService = currentUserService;
            _producer = producer;
        }

        public async Task<TicketDto> AddTicketAsync(TicketCreateDto request)
        {

            //var requestDto = new TriageRequest
            //{
            //  ticketMessage = request.ticketMessage
            //};


            //     TriageReport? result = await GetTriageReport(requestDto);

            var ticketEntity = new Ticket
            {
                Id = Guid.NewGuid(),
                Description = request.ticketMessage.Trim(),
                Status = TicketStatus.Open,
                CreatedAt = DateTime.Now,

                /* Pending task retrieve the logged in user detail */
                CreatedByUserId = _currentUserService.UserId,
                CategoryId = 7,
                Priority = Priority.NotClassified
            };
            //   string encyrpted = await _key.Encrypt(ticket.Location);
            //string decyrpted = await _key.Decrypt(encyrpted);

            _context.Tickets.Add(ticketEntity);
            await _context.SaveChangesAsync();

            await publishTicketCreatedEvent(ticketEntity);

            var ticketDto = ConvertToDto(ticketEntity);
            return ticketDto;
        }

        private async Task publishTicketCreatedEvent(Ticket ticketEntity)
        {
            var ticketEvent = new TicketCreatedEvent
            {
                TicketId = ticketEntity.Id,
                Description = ticketEntity.Description
            };

            await _producer.PublishAsync(ticketEvent);
        }

        private async Task<TriageReport> GetTriageReport(TriageRequest requestDto)
        {
            var result = await _ticketAiService.AnalyzeTicketAsync(requestDto);
            return result;
        }

        public async Task<bool> DeleteTicketAsync(Guid id)
        {

            var ticket = await _context.Tickets.FindAsync(id);
            if (ticket is null)
                return false;

            _context.Tickets.Remove(ticket);
            await _context.SaveChangesAsync();

            return true;

        }

        public async Task<IEnumerable<TicketDto>> GetTicketsAsync()
        {
            var databaseTickets = await _context.Tickets.ToListAsync();

            var clientTickets = new List<TicketDto>();

            foreach (var dbTicket in databaseTickets)
            {
                var dto = ConvertToDto(dbTicket);
                clientTickets.Add(dto);
            }
            return clientTickets.OrderByDescending(t => t.CreatedAt);
        }

        public async Task<TicketDto> GetTicketByIdAsync(Guid ticketId)
        {

            var ticket = await _context.Tickets
            .Where(s => s.Id.Equals(ticketId))
            .FirstAsync();

            var ticketDto = ConvertToDto(ticket);

            return ticketDto;
        }

        public async Task<Ticket?> UpdateTicketAsync(TicketUpdateDto ticket)
        {
            var ticketDetail = await _context.Tickets
                .FindAsync(ticket.ticketId);

            if (ticketDetail is null)
                return null;

            var requestDto = new TriageRequest
            {
                ticketMessage = ticket.ticketMessage
            };

            //ticketDetail.Title = ticket.Title;
            ticketDetail.Description = ticket.ticketMessage;
            ticketDetail.CategoryId = 7;
            ticketDetail.Priority = Priority.NotClassified;


            //TriageReport? result = await GetTriageReport(requestDto);
            //ticketDetail.CategoryId = (int)(TicketCategory)result.Category;
            //ticketDetail.Priority = (Priority)result.Urgency;

            try
            {
                await _context.SaveChangesAsync();
                await publishTicketCreatedEvent(ticketDetail);
                return ticketDetail;
            }
            catch (DbUpdateConcurrencyException)
            {
                throw;
            }
        }

        public async Task<bool> UpdateTicketStatusAsync(Guid ticketId, string ticketStatus)
        {
            var ticketDetail = await _context.Tickets
                .FindAsync(ticketId);

            if (ticketDetail is null)
                return false;

            ticketDetail.Status = (TicketStatus)Enum.Parse(typeof(TicketStatus), ticketStatus);

            try
            {
                await _context.SaveChangesAsync();
                return true;
            }
            catch (DbUpdateConcurrencyException)
            {
                throw;
            }
        }

        public TicketDto ConvertToDto(Ticket dbTicket)
        {
            var dto = new TicketDto
            {
                Id = dbTicket.Id,
                TicketNumber = dbTicket.TicketNumber,
                Title = dbTicket.Title,
                Description = dbTicket.Description,
                CreatedAt = dbTicket.CreatedAt,
                Priority = ((Priority)dbTicket.Priority).ToString(),
                Status = ((TicketStatus)dbTicket.Status).ToString(),
                Category = ((TicketCategory)dbTicket.CategoryId).ToString()
            };

            return dto;
        }

        public async Task<TicketDashboardDTO> GetTicketsAsync(PaginationParams pagination, CancellationToken ct)
        {
            var query = _context.Tickets
                    .AsNoTracking()
                    .AsQueryable();

            // 1. Search filter
            if (!string.IsNullOrWhiteSpace(pagination.Search))
            {
                bool isNumber = long.TryParse(pagination.Search, out long ticketNumber);

                query = query.Where(t =>
                    t.Title.Contains(pagination.Search) ||
                    t.Description.Contains(pagination.Search) ||
                   (isNumber && t.TicketNumber == ticketNumber));
                    
            }

            // 2. Status filter
            if (pagination.Status is not null)
            {
                query = query.Where(t => t.Status == pagination.Status);
            }

            // 3. Sorting and pagination
            var result = await query
                .OrderByDescending(t => t.CreatedAt)
                .ToPagedResultAsync(pagination, ct);

            // get ticketStatus model 
            var ticketStatus = GetTicketStatusCount();


            var clientTickets = new List<TicketDto>();
            clientTickets = result.Items.Select(t => ConvertToDto(t)).ToList();

            var Tickets = new PagedResult<TicketDto>(clientTickets, result.Page, result.PageSize, result.TotalCount);

            return new TicketDashboardDTO
            {
                Tickets = Tickets,
                TicketStatusCounts = ticketStatus
            };
        }

        private TicketStatusCounts GetTicketStatusCount()
        {
            int totalCount = _context.Tickets.Count();
            int openCount = _context.Tickets.Count(t => t.Status == TicketStatus.Open);
            int inprogressCount = _context.Tickets.Count(t => t.Status == TicketStatus.InProgress);
            int resolvedCount = _context.Tickets.Count(t => t.Status == TicketStatus.Resolved);
            int closedCount = _context.Tickets.Count(t => t.Status == TicketStatus.Closed);

            return new TicketStatusCounts
            {
                TotalTicketCount = totalCount,
                OpenTicketCount = openCount,
                InProgressTicketCount = inprogressCount,
                ResolvedTicketCount = resolvedCount,
                ClosedTicketCount = closedCount
            };
        }
    }
}
