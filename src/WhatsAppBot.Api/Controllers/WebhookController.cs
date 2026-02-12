using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using WhatsAppBot.Api.Models;
using WhatsAppBot.Api.Services;

namespace WhatsAppBot.Api.Controllers;

/// <summary>
/// Handles the WhatsApp Cloud API webhook.
/// - GET:  Webhook verification (required by Meta during setup)
/// - POST: Incoming messages from users
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class WebhookController : ControllerBase
{
    private readonly IConversationFlowService _conversationFlow;
    private readonly IConfiguration _config;
    private readonly ILogger<WebhookController> _logger;

    public WebhookController(
        IConversationFlowService conversationFlow,
        IConfiguration config,
        ILogger<WebhookController> logger)
    {
        _conversationFlow = conversationFlow;
        _config = config;
        _logger = logger;
    }

    /// <summary>
    /// Webhook verification endpoint.
    /// Meta sends a GET request with a challenge token during webhook setup.
    /// You must return the challenge to verify ownership.
    /// </summary>
    [HttpGet]
    public IActionResult VerifyWebhook(
        [FromQuery(Name = "hub.mode")] string? mode,
        [FromQuery(Name = "hub.verify_token")] string? verifyToken,
        [FromQuery(Name = "hub.challenge")] string? challenge)
    {
        var expectedToken = _config["WhatsApp:VerifyToken"];

        if (mode == "subscribe" && verifyToken == expectedToken)
        {
            _logger.LogInformation("Webhook verified successfully");
            return Ok(challenge);
        }

        _logger.LogWarning("Webhook verification failed. Mode: {Mode}, Token match: {Match}",
            mode, verifyToken == expectedToken);
        return Forbid();
    }

    /// <summary>
    /// Receives incoming WhatsApp messages and routes them to the conversation flow.
    /// Returns 200 OK immediately to prevent Meta from retrying.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> ReceiveMessage([FromBody] JsonElement body)
    {
        // Always return 200 to WhatsApp to acknowledge receipt
        try
        {
            _logger.LogInformation("Webhook received: {Body}", body.GetRawText());

            var payload = body.Deserialize<WhatsAppWebhookPayload>(new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (payload?.Entry == null) return Ok();

            foreach (var entry in payload.Entry)
            {
                foreach (var change in entry.Changes)
                {
                    if (change.Value.Messages == null) continue;

                    foreach (var message in change.Value.Messages)
                    {
                        var phoneNumber = message.From;
                        var messageText = ExtractMessageText(message);

                        if (string.IsNullOrEmpty(messageText))
                        {
                            _logger.LogWarning("Empty message from {Phone}, type: {Type}",
                                phoneNumber, message.Type);
                            continue;
                        }

                        _logger.LogInformation("Processing message from {Phone}: {Text}",
                            phoneNumber, messageText);

                        // Process asynchronously but don't await to return 200 quickly
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                await _conversationFlow.HandleIncomingMessageAsync(
                                    phoneNumber, messageText, message.Type);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Error processing message from {Phone}", phoneNumber);
                            }
                        });
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error parsing webhook payload");
        }

        return Ok();
    }

    /// <summary>
    /// Extracts the message text from different message types
    /// (text, button reply, list reply).
    /// </summary>
    private static string ExtractMessageText(WebhookMessage message)
    {
        return message.Type switch
        {
            "text" => message.Text?.Body ?? string.Empty,
            "interactive" when message.Interactive?.ButtonReply != null
                => message.Interactive.ButtonReply.Id,
            "interactive" when message.Interactive?.ListReply != null
                => message.Interactive.ListReply.Id,
            _ => string.Empty
        };
    }
}
