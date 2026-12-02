using Microsoft.AspNetCore.SignalR;

namespace TecNM.Api.Hubs;

/// <summary>
/// Real-time notification payload broadcast to connected Dashboard clients.
/// </summary>
public sealed record IncomesRealtimeEvent(
    string Type,
    string Title,
    string Message,
    string? Reference,
    decimal? Amount,
    DateTimeOffset Timestamp);

/// <summary>
/// Bidirectional SignalR Hub for real-time cashier, debt, and deposit alerts.
/// Mapped at /hubs/incomes.
/// </summary>
public sealed class IncomesHub : Hub
{
    public const string NotificationMethod = "IncomesNotification";

    public override async Task OnConnectedAsync()
    {
        await Clients.Caller.SendAsync(NotificationMethod, new IncomesRealtimeEvent(
            Type: "CONNECTED",
            Title: "Conexión en tiempo real activa",
            Message: "Dashboard conectado al canal SignalR de TecNM_Incomes.",
            Reference: null,
            Amount: null,
            Timestamp: DateTimeOffset.UtcNow));

        await base.OnConnectedAsync();
    }
}
