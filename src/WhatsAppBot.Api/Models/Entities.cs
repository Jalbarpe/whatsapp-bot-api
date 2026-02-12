namespace WhatsAppBot.Api.Models;

/// <summary>
/// Represents a client/user who interacts via WhatsApp.
/// Stores personal data collected through the conversational flow.
/// </summary>
public class Client
{
    public int Id { get; set; }
    public string WhatsAppPhoneNumber { get; set; } = string.Empty;
    
    // Personal data collected during onboarding
    public string? FullName { get; set; }
    public string? DocumentType { get; set; }       // CC, CE, NIT, Pasaporte
    public string? DocumentNumber { get; set; }
    public string? Email { get; set; }
    public string? City { get; set; }
    public string? ProjectOfInterest { get; set; }  // Which construction project
    public string? Budget { get; set; }              // Budget range
    
    // Conversation state management
    public ConversationStep CurrentStep { get; set; } = ConversationStep.Welcome;
    public bool OnboardingCompleted { get; set; } = false;
    
    // Audit fields
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Defines each step of the onboarding conversation flow.
/// Acts as a finite state machine for the WhatsApp chat.
/// </summary>
public enum ConversationStep
{
    Welcome = 0,
    AskFullName = 1,
    AskDocumentType = 2,
    AskDocumentNumber = 3,
    AskEmail = 4,
    AskCity = 5,
    AskProjectOfInterest = 6,
    AskBudget = 7,
    Confirmation = 8,
    Completed = 9
}

/// <summary>
/// Stores a log of every message exchanged (inbound and outbound).
/// Useful for auditing and debugging conversation flows.
/// </summary>
public class MessageLog
{
    public long Id { get; set; }
    public int ClientId { get; set; }
    public Client Client { get; set; } = null!;
    
    public string Direction { get; set; } = "inbound"; // inbound | outbound
    public string MessageBody { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Available construction projects that the company offers.
/// Displayed as options during the onboarding flow.
/// </summary>
public class ConstructionProject
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}
