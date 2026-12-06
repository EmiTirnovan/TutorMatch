using TutorMatch.Api.Common.Results;

namespace TutorMatch.Api.Features.Chat;

public static class TutorChatErrors
{
    public static readonly Error EmptyConversation = Error.Validation(
        "Chat.EmptyConversation", "Conversația trebuie să conțină cel puțin un mesaj.");

    public static readonly Error TooManyMessages = Error.Validation(
        "Chat.TooManyMessages", "Conversația este prea lungă. Începe o conversație nouă.");

    public static readonly Error InvalidRole = Error.Validation(
        "Chat.InvalidRole", "Rolul unui mesaj poate fi doar „user” sau „assistant”.");

    public static readonly Error EmptyMessage = Error.Validation(
        "Chat.EmptyMessage", "Mesajele nu pot fi goale.");

    public static readonly Error MessageTooLong = Error.Validation(
        "Chat.MessageTooLong", "Un mesaj este prea lung.");

    public static readonly Error LastMessageNotFromUser = Error.Validation(
        "Chat.LastMessageNotFromUser", "Ultimul mesaj din conversație trebuie să fie al utilizatorului.");

    public static readonly Error Unavailable = Error.Unavailable(
        "Chat.Unavailable", "Asistentul nu este disponibil momentan. Încearcă din nou în câteva momente.");
}
