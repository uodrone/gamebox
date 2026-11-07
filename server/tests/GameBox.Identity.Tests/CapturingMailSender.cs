using System.Collections.Concurrent;
using GameBox.Identity.Features.Email.Services;
using MimeKit;

namespace GameBox.Identity.Tests;

/// <summary>Письма в памяти теста вместо отправки.</summary>
public sealed class CapturingMailSender : IMailSender
{
    public ConcurrentQueue<MimeMessage> Sent { get; } = new();

    public Task SendAsync(MimeMessage message, CancellationToken ct)
    {
        Sent.Enqueue(message);
        return Task.CompletedTask;
    }

    public MimeMessage? LastTo(string email) => Sent.LastOrDefault(m => m.To.Mailboxes.Any(a => a.Address == email));
}
