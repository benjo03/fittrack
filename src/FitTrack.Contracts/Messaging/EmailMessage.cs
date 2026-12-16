namespace FitTrack.Contracts.Messaging;

public sealed record EmailMessage(string To, string Subject, string Body);
