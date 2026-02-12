using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using WhatsAppBot.Api.Models;

namespace WhatsAppBot.Api.Services;

/// <summary>
/// Handles outbound communication with the WhatsApp Cloud API.
/// Sends text messages, interactive buttons, and list messages.
/// </summary>
public interface IWhatsAppClientService
{
    Task SendTextMessageAsync(string to, string message);
    Task SendButtonMessageAsync(string to, string bodyText, List<(string id, string title)> buttons);
    Task SendListMessageAsync(string to, string bodyText, string buttonLabel, string sectionTitle, List<(string id, string title, string? description)> rows);
}

public class WhatsAppClientService : IWhatsAppClientService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _config;
    private readonly ILogger<WhatsAppClientService> _logger;

    private string PhoneNumberId => _config["WhatsApp:PhoneNumberId"]!;
    private string ApiVersion => _config["WhatsApp:ApiVersion"] ?? "v21.0";
    private string BaseUrl => $"https://graph.facebook.com/{ApiVersion}/{PhoneNumberId}/messages";

    public WhatsAppClientService(
        HttpClient httpClient,
        IConfiguration config,
        ILogger<WhatsAppClientService> logger)
    {
        _httpClient = httpClient;
        _config = config;
        _logger = logger;

        _httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", _config["WhatsApp:AccessToken"]);
    }

    public async Task SendTextMessageAsync(string to, string message)
    {
        var payload = new SendTextMessageRequest
        {
            To = to,
            Text = new SendText { Body = message }
        };

        await SendAsync(payload);
    }

    public async Task SendButtonMessageAsync(string to, string bodyText, List<(string id, string title)> buttons)
    {
        var payload = new SendInteractiveMessageRequest
        {
            To = to,
            Interactive = new InteractiveMessage
            {
                Type = "button",
                Body = new InteractiveBody { Text = bodyText },
                Action = new InteractiveAction
                {
                    Buttons = buttons.Select(b => new InteractiveButton
                    {
                        Reply = new ButtonReplyPayload { Id = b.id, Title = b.title }
                    }).ToList()
                }
            }
        };

        await SendAsync(payload);
    }

    public async Task SendListMessageAsync(string to, string bodyText, string buttonLabel, string sectionTitle, List<(string id, string title, string? description)> rows)
    {
        var payload = new SendInteractiveMessageRequest
        {
            To = to,
            Interactive = new InteractiveMessage
            {
                Type = "list",
                Body = new InteractiveBody { Text = bodyText },
                Action = new InteractiveAction
                {
                    Button = buttonLabel,
                    Sections = new List<InteractiveSection>
                    {
                        new()
                        {
                            Title = sectionTitle,
                            Rows = rows.Select(r => new SectionRow
                            {
                                Id = r.id,
                                Title = r.title,
                                Description = r.description
                            }).ToList()
                        }
                    }
                }
            }
        };

        await SendAsync(payload);
    }

    private async Task SendAsync<T>(T payload)
    {
        var json = JsonSerializer.Serialize(payload);
        _logger.LogInformation("Sending to WhatsApp API: {Json}", json);

        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync(BaseUrl, content);

        var responseBody = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("WhatsApp API error: {StatusCode} - {Body}", response.StatusCode, responseBody);
            throw new HttpRequestException($"WhatsApp API returned {response.StatusCode}: {responseBody}");
        }

        _logger.LogInformation("WhatsApp API response: {Body}", responseBody);
    }
}
