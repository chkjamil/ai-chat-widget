using Microsoft.AspNetCore.Mvc;
using AiChatWidget.Api.Models;
using AiChatWidget.Api.Services;

namespace AiChatWidget.Api.Controllers;

[ApiController]
[Route("api")]
public class ChatController : ControllerBase
{
    private readonly OllamaService           _ollama;
    private readonly LeadService             _leads;
    private readonly ILogger<ChatController> _logger;

    public ChatController(OllamaService ollama, LeadService leads, ILogger<ChatController> logger)
    {
        _ollama = ollama;
        _leads  = leads;
        _logger = logger;
    }

    /// <summary>POST /api/chat — send a message, get an AI reply.</summary>
    [HttpPost("chat")]
    public async Task<IActionResult> Chat([FromBody] ChatRequest req)
    {
        if (req.Messages is not { Count: > 0 })
            return BadRequest(new { error = "messages array is required" });

        var sessionId = req.SessionId ?? Guid.NewGuid().ToString("N");
        var (reply, requestLead, sources) = await _ollama.ChatAsync(req.Messages, req.LeadCaptured);

        _logger.LogInformation(
            "Chat — session:{Session} turns:{Turns} sources:{Sources}",
            sessionId, req.Messages.Count, sources.Count);

        return Ok(new ChatResponse
        {
            Reply              = reply,
            SessionId          = sessionId,
            RequestLeadCapture = requestLead,
            Sources            = sources
        });
    }

    /// <summary>POST /api/lead — save a captured lead to the database.</summary>
    [HttpPost("lead")]
    public async Task<IActionResult> CaptureLead([FromBody] LeadRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Email))
            return BadRequest(new { error = "email is required" });

        var id = await _leads.SaveLeadAsync(req);
        return Ok(new { success = true, id });
    }

    /// <summary>GET /api/leads — list captured leads (protect this in production).</summary>
    [HttpGet("leads")]
    public async Task<IActionResult> GetLeads(
        [FromQuery] int  limit           = 50,
        [FromQuery] bool uncontactedOnly = false)
    {
        var leads = await _leads.GetLeadsAsync(limit, uncontactedOnly);
        return Ok(leads);
    }

    /// <summary>PATCH /api/leads/{id}/contacted — mark a lead as contacted.</summary>
    [HttpPatch("leads/{id:int}/contacted")]
    public async Task<IActionResult> MarkContacted(int id)
    {
        await _leads.MarkContactedAsync(id);
        return Ok(new { success = true });
    }

    /// <summary>GET /api/health — liveness check.</summary>
    [HttpGet("health")]
    public IActionResult Health() =>
        Ok(new { status = "healthy", utc = DateTime.UtcNow });
}
