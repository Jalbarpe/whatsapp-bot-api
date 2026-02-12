using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WhatsAppBot.Api.Data;

namespace WhatsAppBot.Api.Controllers;

/// <summary>
/// Admin endpoints to query registered clients and message logs.
/// In production, add authentication middleware (JWT, API Key, etc.).
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class AdminController : ControllerBase
{
    private readonly AppDbContext _db;

    public AdminController(AppDbContext db) => _db = db;

    /// <summary>
    /// Get all registered clients with optional filtering.
    /// </summary>
    [HttpGet("clients")]
    public async Task<IActionResult> GetClients(
        [FromQuery] bool? completedOnly,
        [FromQuery] string? city,
        [FromQuery] string? project,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var query = _db.Clients.AsQueryable();

        if (completedOnly == true)
            query = query.Where(c => c.OnboardingCompleted);

        if (!string.IsNullOrEmpty(city))
            query = query.Where(c => c.City != null && c.City.ToLower().Contains(city.ToLower()));

        if (!string.IsNullOrEmpty(project))
            query = query.Where(c => c.ProjectOfInterest != null &&
                                     c.ProjectOfInterest.ToLower().Contains(project.ToLower()));

        var total = await query.CountAsync();
        var clients = await query
            .OrderByDescending(c => c.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new
            {
                c.Id,
                c.WhatsAppPhoneNumber,
                c.FullName,
                c.DocumentType,
                c.DocumentNumber,
                c.Email,
                c.City,
                c.ProjectOfInterest,
                c.Budget,
                c.OnboardingCompleted,
                c.CurrentStep,
                c.CreatedAt,
                c.UpdatedAt
            })
            .ToListAsync();

        return Ok(new { total, page, pageSize, data = clients });
    }

    /// <summary>
    /// Get a specific client by ID with their message history.
    /// </summary>
    [HttpGet("clients/{id:int}")]
    public async Task<IActionResult> GetClient(int id)
    {
        var client = await _db.Clients.FindAsync(id);
        if (client == null) return NotFound();

        var messages = await _db.MessageLogs
            .Where(m => m.ClientId == id)
            .OrderBy(m => m.Timestamp)
            .Select(m => new
            {
                m.Direction,
                m.MessageBody,
                m.Timestamp
            })
            .ToListAsync();

        return Ok(new { client, messages });
    }

    /// <summary>
    /// Dashboard stats: total clients, completed, by city, by project.
    /// </summary>
    [HttpGet("stats")]
    public async Task<IActionResult> GetStats()
    {
        var totalClients = await _db.Clients.CountAsync();
        var completedClients = await _db.Clients.CountAsync(c => c.OnboardingCompleted);
        var inProgressClients = totalClients - completedClients;

        var byCity = await _db.Clients
            .Where(c => c.City != null && c.OnboardingCompleted)
            .GroupBy(c => c.City)
            .Select(g => new { City = g.Key, Count = g.Count() })
            .OrderByDescending(g => g.Count)
            .ToListAsync();

        var byProject = await _db.Clients
            .Where(c => c.ProjectOfInterest != null && c.OnboardingCompleted)
            .GroupBy(c => c.ProjectOfInterest)
            .Select(g => new { Project = g.Key, Count = g.Count() })
            .OrderByDescending(g => g.Count)
            .ToListAsync();

        var totalMessages = await _db.MessageLogs.CountAsync();

        return Ok(new
        {
            totalClients,
            completedClients,
            inProgressClients,
            totalMessages,
            byCity,
            byProject
        });
    }
}
