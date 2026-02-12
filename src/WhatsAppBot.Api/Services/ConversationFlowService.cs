using Microsoft.EntityFrameworkCore;
using WhatsAppBot.Api.Data;
using WhatsAppBot.Api.Models;

namespace WhatsAppBot.Api.Services;

/// <summary>
/// Orchestrates the entire onboarding conversation flow.
/// Uses a finite state machine pattern: each ConversationStep maps to 
/// a handler that validates input, stores data, and moves to the next step.
/// </summary>
public interface IConversationFlowService
{
    Task HandleIncomingMessageAsync(string phoneNumber, string messageText, string messageType);
}

public class ConversationFlowService : IConversationFlowService
{
    private readonly AppDbContext _db;
    private readonly IWhatsAppClientService _whatsApp;
    private readonly ILogger<ConversationFlowService> _logger;

    // Company name - customize this
    private const string CompanyName = "Constructora XYZ";

    public ConversationFlowService(
        AppDbContext db,
        IWhatsAppClientService whatsApp,
        ILogger<ConversationFlowService> logger)
    {
        _db = db;
        _whatsApp = whatsApp;
        _logger = logger;
    }

    public async Task HandleIncomingMessageAsync(string phoneNumber, string messageText, string messageType)
    {
        // Get or create the client record
        var client = await _db.Clients
            .FirstOrDefaultAsync(c => c.WhatsAppPhoneNumber == phoneNumber);

        if (client == null)
        {
            client = new Client { WhatsAppPhoneNumber = phoneNumber };
            _db.Clients.Add(client);
            await _db.SaveChangesAsync();
        }

        // Log inbound message
        _db.MessageLogs.Add(new MessageLog
        {
            ClientId = client.Id,
            Direction = "inbound",
            MessageBody = messageText
        });
        await _db.SaveChangesAsync();

        // If onboarding is already completed, handle post-onboarding
        if (client.OnboardingCompleted)
        {
            await HandlePostOnboardingAsync(client, messageText);
            return;
        }

        // Route to the appropriate step handler
        await ProcessStepAsync(client, messageText);
    }

    private async Task ProcessStepAsync(Client client, string userInput)
    {
        switch (client.CurrentStep)
        {
            case ConversationStep.Welcome:
                await HandleWelcomeAsync(client);
                break;

            case ConversationStep.AskFullName:
                await HandleFullNameAsync(client, userInput);
                break;

            case ConversationStep.AskDocumentType:
                await HandleDocumentTypeAsync(client, userInput);
                break;

            case ConversationStep.AskDocumentNumber:
                await HandleDocumentNumberAsync(client, userInput);
                break;

            case ConversationStep.AskEmail:
                await HandleEmailAsync(client, userInput);
                break;

            case ConversationStep.AskCity:
                await HandleCityAsync(client, userInput);
                break;

            case ConversationStep.AskProjectOfInterest:
                await HandleProjectOfInterestAsync(client, userInput);
                break;

            case ConversationStep.AskBudget:
                await HandleBudgetAsync(client, userInput);
                break;

            case ConversationStep.Confirmation:
                await HandleConfirmationAsync(client, userInput);
                break;

            default:
                await SendAndLogAsync(client, "Ocurrió un error. Escribe *hola* para reiniciar.");
                break;
        }
    }

    // ──────────────────────────────────────────────
    // STEP HANDLERS
    // ──────────────────────────────────────────────

    private async Task HandleWelcomeAsync(Client client)
    {
        var message = $"👋 ¡Bienvenido a *{CompanyName}*!\n\n" +
                      "Soy tu asistente virtual y te ayudaré a registrarte para que uno de nuestros asesores pueda contactarte.\n\n" +
                      "El proceso es rápido, solo necesito algunos datos. ¿Comenzamos?";

        await _whatsApp.SendButtonMessageAsync(
            client.WhatsAppPhoneNumber,
            message,
            new List<(string, string)>
            {
                ("start_yes", "✅ Sí, empecemos"),
                ("start_no", "❌ No, gracias")
            });

        await LogOutbound(client, message);

        // Move to next step regardless - we'll handle the response there
        client.CurrentStep = ConversationStep.AskFullName;
        await UpdateClientAsync(client);
    }

    private async Task HandleFullNameAsync(Client client, string userInput)
    {
        // Check if user declined
        if (userInput.Equals("start_no", StringComparison.OrdinalIgnoreCase) ||
            userInput.Contains("no, gracias", StringComparison.OrdinalIgnoreCase))
        {
            await SendAndLogAsync(client,
                "Entendemos. Si cambias de opinión, escríbenos en cualquier momento. ¡Que tengas un excelente día! 🙏");
            client.CurrentStep = ConversationStep.Welcome; // Reset
            await UpdateClientAsync(client);
            return;
        }

        // If this is the first message after Welcome (button reply), ask for name
        if (userInput.Equals("start_yes", StringComparison.OrdinalIgnoreCase) ||
            userInput.Contains("sí", StringComparison.OrdinalIgnoreCase) ||
            userInput.Contains("empecemos", StringComparison.OrdinalIgnoreCase))
        {
            await SendAndLogAsync(client,
                "¡Perfecto! 📝\n\nPor favor, escribe tu *nombre completo*:");
            return; // Stay in this step waiting for the actual name
        }

        // Validate name (at least 2 words, only letters and spaces)
        var trimmed = userInput.Trim();
        if (trimmed.Length < 3 || !trimmed.Any(char.IsLetter))
        {
            await SendAndLogAsync(client,
                "❌ Por favor ingresa un nombre válido (mínimo 3 caracteres).\n\nEscribe tu *nombre completo*:");
            return;
        }

        client.FullName = trimmed;
        client.CurrentStep = ConversationStep.AskDocumentType;
        await UpdateClientAsync(client);

        await _whatsApp.SendButtonMessageAsync(
            client.WhatsAppPhoneNumber,
            $"Gracias *{client.FullName}* 👍\n\nAhora selecciona tu *tipo de documento*:",
            new List<(string, string)>
            {
                ("doc_cc", "Cédula (CC)"),
                ("doc_ce", "Céd. Extranj. (CE)"),
                ("doc_nit", "NIT")
            });

        await LogOutbound(client, "Pregunta tipo de documento");
    }

    private async Task HandleDocumentTypeAsync(Client client, string userInput)
    {
        var docType = userInput.ToLower() switch
        {
            "doc_cc" or "cc" or "cédula" or "cedula" => "CC",
            "doc_ce" or "ce" or "cédula extranjería" => "CE",
            "doc_nit" or "nit" => "NIT",
            _ => null
        };

        if (docType == null)
        {
            await _whatsApp.SendButtonMessageAsync(
                client.WhatsAppPhoneNumber,
                "❌ Por favor selecciona una opción válida:",
                new List<(string, string)>
                {
                    ("doc_cc", "Cédula (CC)"),
                    ("doc_ce", "Céd. Extranj. (CE)"),
                    ("doc_nit", "NIT")
                });
            await LogOutbound(client, "Tipo de documento inválido, reintento");
            return;
        }

        client.DocumentType = docType;
        client.CurrentStep = ConversationStep.AskDocumentNumber;
        await UpdateClientAsync(client);

        await SendAndLogAsync(client,
            $"Perfecto, tipo: *{docType}*.\n\nAhora escribe tu *número de documento*:");
    }

    private async Task HandleDocumentNumberAsync(Client client, string userInput)
    {
        var trimmed = userInput.Trim().Replace(".", "").Replace(",", "").Replace(" ", "");

        if (trimmed.Length < 5 || !trimmed.All(char.IsDigit))
        {
            await SendAndLogAsync(client,
                "❌ El número de documento debe tener al menos 5 dígitos y solo contener números.\n\nPor favor, intenta de nuevo:");
            return;
        }

        client.DocumentNumber = trimmed;
        client.CurrentStep = ConversationStep.AskEmail;
        await UpdateClientAsync(client);

        await SendAndLogAsync(client,
            "📧 Ahora escribe tu *correo electrónico*:\n\n_(Ejemplo: juan.perez@email.com)_");
    }

    private async Task HandleEmailAsync(Client client, string userInput)
    {
        var trimmed = userInput.Trim().ToLower();

        // Basic email validation
        if (!IsValidEmail(trimmed))
        {
            await SendAndLogAsync(client,
                "❌ El correo no parece válido. Debe tener el formato: nombre@dominio.com\n\nPor favor, intenta de nuevo:");
            return;
        }

        client.Email = trimmed;
        client.CurrentStep = ConversationStep.AskCity;
        await UpdateClientAsync(client);

        await _whatsApp.SendListMessageAsync(
            client.WhatsAppPhoneNumber,
            "🏙️ ¿En qué *ciudad* estás ubicado?",
            "Seleccionar ciudad",
            "Ciudades disponibles",
            new List<(string, string, string?)>
            {
                ("city_bogota", "Bogotá", "Capital del país"),
                ("city_medellin", "Medellín", "Ciudad de la eterna primavera"),
                ("city_cali", "Cali", "Sucursal del cielo"),
                ("city_barranquilla", "Barranquilla", "La puerta de oro"),
                ("city_chia", "Chía", "Sabana de Bogotá"),
                ("city_otra", "Otra ciudad", "Escríbenos cuál")
            });

        await LogOutbound(client, "Pregunta ciudad");
    }

    private async Task HandleCityAsync(Client client, string userInput)
    {
        var city = userInput.ToLower() switch
        {
            "city_bogota" => "Bogotá",
            "city_medellin" => "Medellín",
            "city_cali" => "Cali",
            "city_barranquilla" => "Barranquilla",
            "city_chia" => "Chía",
            "city_otra" => null, // Will ask to type it
            _ => userInput.Trim() // Free text input
        };

        if (city == null)
        {
            await SendAndLogAsync(client, "Escribe el nombre de tu ciudad:");
            return; // Stay in same step
        }

        if (city.Length < 3)
        {
            await SendAndLogAsync(client, "❌ Por favor ingresa un nombre de ciudad válido:");
            return;
        }

        client.City = city;
        client.CurrentStep = ConversationStep.AskProjectOfInterest;
        await UpdateClientAsync(client);

        // Load available projects from database
        var projects = await _db.ConstructionProjects
            .Where(p => p.IsActive)
            .ToListAsync();

        var rows = projects.Select(p => (
            id: $"project_{p.Id}",
            title: p.Name,
            description: (string?)$"{p.Location} - {p.Description}"
        )).ToList();

        await _whatsApp.SendListMessageAsync(
            client.WhatsAppPhoneNumber,
            "🏗️ ¿Cuál de nuestros *proyectos* te interesa?",
            "Ver proyectos",
            "Proyectos disponibles",
            rows);

        await LogOutbound(client, "Pregunta proyecto de interés");
    }

    private async Task HandleProjectOfInterestAsync(Client client, string userInput)
    {
        string? projectName = null;

        // Check if it's a selection from the list
        if (userInput.StartsWith("project_", StringComparison.OrdinalIgnoreCase))
        {
            var idStr = userInput.Replace("project_", "");
            if (int.TryParse(idStr, out var projectId))
            {
                var project = await _db.ConstructionProjects.FindAsync(projectId);
                projectName = project?.Name;
            }
        }

        // If not a list selection, try to match by text
        if (projectName == null)
        {
            var matchedProject = await _db.ConstructionProjects
                .Where(p => p.IsActive && p.Name.ToLower().Contains(userInput.ToLower().Trim()))
                .FirstOrDefaultAsync();

            projectName = matchedProject?.Name ?? userInput.Trim();
        }

        if (string.IsNullOrWhiteSpace(projectName))
        {
            await SendAndLogAsync(client, "❌ Por favor selecciona o escribe un proyecto válido:");
            return;
        }

        client.ProjectOfInterest = projectName;
        client.CurrentStep = ConversationStep.AskBudget;
        await UpdateClientAsync(client);

        await _whatsApp.SendButtonMessageAsync(
            client.WhatsAppPhoneNumber,
            $"¡Excelente elección! 🏗️ *{projectName}*\n\n💰 ¿Cuál es tu *rango de presupuesto*?",
            new List<(string, string)>
            {
                ("budget_low", "Hasta $200M"),
                ("budget_mid", "$200M - $500M"),
                ("budget_high", "Más de $500M")
            });

        await LogOutbound(client, "Pregunta presupuesto");
    }

    private async Task HandleBudgetAsync(Client client, string userInput)
    {
        var budget = userInput.ToLower() switch
        {
            "budget_low" => "Hasta $200 millones",
            "budget_mid" => "$200 - $500 millones",
            "budget_high" => "Más de $500 millones",
            _ => userInput.Trim()
        };

        if (string.IsNullOrWhiteSpace(budget))
        {
            await SendAndLogAsync(client, "❌ Por favor selecciona o escribe tu rango de presupuesto:");
            return;
        }

        client.Budget = budget;
        client.CurrentStep = ConversationStep.Confirmation;
        await UpdateClientAsync(client);

        // Show summary for confirmation
        var summary = "📋 *Resumen de tu registro:*\n\n" +
                      $"👤 Nombre: {client.FullName}\n" +
                      $"🪪 Documento: {client.DocumentType} {client.DocumentNumber}\n" +
                      $"📧 Email: {client.Email}\n" +
                      $"🏙️ Ciudad: {client.City}\n" +
                      $"🏗️ Proyecto: {client.ProjectOfInterest}\n" +
                      $"💰 Presupuesto: {client.Budget}\n\n" +
                      "¿Los datos son correctos?";

        await _whatsApp.SendButtonMessageAsync(
            client.WhatsAppPhoneNumber,
            summary,
            new List<(string, string)>
            {
                ("confirm_yes", "✅ Confirmar"),
                ("confirm_no", "🔄 Corregir datos")
            });

        await LogOutbound(client, "Resumen para confirmación");
    }

    private async Task HandleConfirmationAsync(Client client, string userInput)
    {
        if (userInput.Equals("confirm_no", StringComparison.OrdinalIgnoreCase) ||
            userInput.Contains("corregir", StringComparison.OrdinalIgnoreCase))
        {
            // Reset to beginning of data collection
            client.CurrentStep = ConversationStep.AskFullName;
            client.FullName = null;
            client.DocumentType = null;
            client.DocumentNumber = null;
            client.Email = null;
            client.City = null;
            client.ProjectOfInterest = null;
            client.Budget = null;
            await UpdateClientAsync(client);

            await SendAndLogAsync(client,
                "Sin problema, vamos a empezar de nuevo. 📝\n\nPor favor, escribe tu *nombre completo*:");
            return;
        }

        if (userInput.Equals("confirm_yes", StringComparison.OrdinalIgnoreCase) ||
            userInput.Contains("confirmar", StringComparison.OrdinalIgnoreCase))
        {
            client.OnboardingCompleted = true;
            client.CurrentStep = ConversationStep.Completed;
            await UpdateClientAsync(client);

            await SendAndLogAsync(client,
                $"🎉 ¡Registro completado exitosamente!\n\n" +
                $"Gracias *{client.FullName}*, un asesor de *{CompanyName}* se pondrá en contacto contigo pronto.\n\n" +
                "Si necesitas algo más, no dudes en escribirnos. ¡Que tengas un excelente día! 🏠✨");
            return;
        }

        // If neither, ask again
        await _whatsApp.SendButtonMessageAsync(
            client.WhatsAppPhoneNumber,
            "Por favor confirma o indica si deseas corregir los datos:",
            new List<(string, string)>
            {
                ("confirm_yes", "✅ Confirmar"),
                ("confirm_no", "🔄 Corregir datos")
            });

        await LogOutbound(client, "Reintento confirmación");
    }

    private async Task HandlePostOnboardingAsync(Client client, string messageText)
    {
        // After onboarding, handle general inquiries
        if (messageText.Contains("reiniciar", StringComparison.OrdinalIgnoreCase) ||
            messageText.Contains("nuevo registro", StringComparison.OrdinalIgnoreCase))
        {
            client.OnboardingCompleted = false;
            client.CurrentStep = ConversationStep.Welcome;
            await UpdateClientAsync(client);
            await HandleWelcomeAsync(client);
            return;
        }

        await SendAndLogAsync(client,
            $"Hola *{client.FullName}* 👋\n\n" +
            "Tu registro ya está completo. Un asesor se pondrá en contacto contigo pronto.\n\n" +
            "Si necesitas actualizar tus datos, escribe *reiniciar*.");
    }

    // ──────────────────────────────────────────────
    // HELPERS
    // ──────────────────────────────────────────────

    private async Task SendAndLogAsync(Client client, string message)
    {
        await _whatsApp.SendTextMessageAsync(client.WhatsAppPhoneNumber, message);
        await LogOutbound(client, message);
    }

    private async Task LogOutbound(Client client, string message)
    {
        _db.MessageLogs.Add(new MessageLog
        {
            ClientId = client.Id,
            Direction = "outbound",
            MessageBody = message.Length > 4096 ? message[..4096] : message
        });
        await _db.SaveChangesAsync();
    }

    private async Task UpdateClientAsync(Client client)
    {
        client.UpdatedAt = DateTime.UtcNow;
        _db.Clients.Update(client);
        await _db.SaveChangesAsync();
    }

    private static bool IsValidEmail(string email)
    {
        try
        {
            var addr = new System.Net.Mail.MailAddress(email);
            return addr.Address == email && email.Contains('.');
        }
        catch
        {
            return false;
        }
    }
}
