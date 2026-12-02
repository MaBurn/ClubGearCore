using ClubGear.Data;
using ClubGear.Data.Migrations;
using ClubGear.Models;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Channels;
using ClubGear.Services.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>
/// CORE-04 (K-02), slice 2: every delivery row carries a unique opaque DeliveryId, the inbox
/// message id it belongs to, and, when a plugin originated it, neither body nor address. Log lines
/// name the channel and the delivery, never the recipient or the subject.
/// </summary>
public sealed class NotificationCorrelationTests : IDisposable
{
    private const string Address = "anna@example.org";

    private readonly SqliteConnection _connection;
    private readonly ApplicationDbContext _db;

    public NotificationCorrelationTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        AddMessageSubstrate_202608310201.ApplyAsync(_db).GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task Every_Delivery_Gets_A_Unique_DeliveryId_And_A_Preset_One_Is_Kept()
    {
        var channel = new RecordingChannel(SmtpEmailNotificationChannel.Name);
        var service = new NotificationService([channel], _db, NullLogger<NotificationService>.Instance);

        await service.NotifyAsync(new NotificationMessage(Address, "Eins", "<p>1</p>", SmtpEmailNotificationChannel.Name));
        await service.NotifyAsync(new NotificationMessage(Address, "Zwei", "<p>2</p>", SmtpEmailNotificationChannel.Name));
        await service.NotifyAsync(new NotificationMessage(Address, "Drei", "<p>3</p>", "unregistered"));
        await service.NotifyAsync(new NotificationMessage(Address, "Vier", "<p>4</p>", SmtpEmailNotificationChannel.Name) { DeliveryId = "preset" });

        var ids = await _db.NotificationRecords.AsNoTracking().OrderBy(r => r.Id).Select(r => r.DeliveryId).ToListAsync();
        Assert.Equal(4, ids.Count);
        Assert.All(ids, id => Assert.False(string.IsNullOrWhiteSpace(id)));
        Assert.Equal(4, ids.Distinct().Count());
        Assert.Equal("preset", ids[3]);

        // The channel sees the id the record stores, so its log lines can name the delivery.
        Assert.Equal(ids.Take(2).Concat(ids.Skip(3)), channel.Sent.Select(m => m.DeliveryId));
    }

    [Fact]
    public async Task A_Core_Delivery_Keeps_Its_Body_And_Address()
    {
        var service = new NotificationService([new RecordingChannel(SmtpEmailNotificationChannel.Name)], _db, NullLogger<NotificationService>.Instance);

        await service.NotifyAsync(new NotificationMessage(Address, "Rechnung", "<p>Hallo</p>", SmtpEmailNotificationChannel.Name));

        var row = await _db.NotificationRecords.AsNoTracking().SingleAsync();
        Assert.Equal(Address, row.Recipient);
        Assert.Equal("<p>Hallo</p>", row.Body);
        Assert.Null(row.SourceModuleId);
    }

    [Fact]
    public async Task A_Plugin_Originated_Row_Has_No_Body_And_No_Address()
    {
        var service = new NotificationService([new RecordingChannel(SmtpEmailNotificationChannel.Name)], _db, NullLogger<NotificationService>.Instance);

        await service.NotifyAsync(new NotificationMessage(Address, "Termin", "<p>Geheim</p>", SmtpEmailNotificationChannel.Name)
        {
            MemberId = 7,
            SourceModuleId = "acme.calendar",
            InboxMessageId = 42,
        });

        var row = await _db.NotificationRecords.AsNoTracking().SingleAsync();
        Assert.Equal("member:7", row.Recipient);
        Assert.Equal(string.Empty, row.Body);
        Assert.Equal("Termin", row.Subject);
        Assert.Equal("acme.calendar", row.SourceModuleId);
        Assert.Equal(7, row.MemberId);
        Assert.Equal(42, row.MessageId);
    }

    [Fact]
    public async Task The_Inbox_Row_And_A_Correlated_Row_Share_The_MessageId()
    {
        var memberId = await SeedMemberAsync();
        var inApp = new InAppNotificationChannel(_db, new MessageService(_db, TimeProvider.System), NullLogger<InAppNotificationChannel>.Instance);
        var service = new NotificationService([inApp, new RecordingChannel(SmtpEmailNotificationChannel.Name)], _db, NullLogger<NotificationService>.Instance);

        // No address at all: the in-app channel must resolve the member from MemberId.
        var inbox = await service.NotifyAsync(new NotificationMessage("", "Termin", "Morgen 18 Uhr", InAppNotificationChannel.Name)
        {
            MemberId = memberId,
            SourceModuleId = "acme.calendar",
        });
        Assert.True(inbox.Success, inbox.Error);
        Assert.NotNull(inbox.MessageId);

        await service.NotifyAsync(new NotificationMessage(Address, "Termin", "<p>Morgen 18 Uhr</p>", SmtpEmailNotificationChannel.Name)
        {
            MemberId = memberId,
            SourceModuleId = "acme.calendar",
            InboxMessageId = inbox.MessageId,
        });

        var posted = await _db.Messages.AsNoTracking().SingleAsync();
        var thread = await _db.MessageThreads.AsNoTracking().SingleAsync();
        var rows = await _db.NotificationRecords.AsNoTracking().OrderBy(r => r.Id).ToListAsync();

        Assert.Equal(posted.Id, inbox.MessageId);
        Assert.Equal("acme.calendar", thread.SourceModuleId);
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal(posted.Id, r.MessageId));
        Assert.All(rows, r => Assert.Equal(memberId, r.MemberId));
        Assert.NotEqual(rows[0].DeliveryId, rows[1].DeliveryId);
    }

    [Fact]
    public async Task Log_Lines_Name_Channel_And_Delivery_But_Never_Address_Or_Subject()
    {
        await SeedMemberAsync(emailInvalid: true);
        var serviceLog = new ListLogger<NotificationService>();
        var inAppLog = new ListLogger<InAppNotificationChannel>();
        var inApp = new InAppNotificationChannel(_db, new MessageService(_db, TimeProvider.System), inAppLog);
        var service = new NotificationService([inApp, new RecordingChannel(SmtpEmailNotificationChannel.Name)], _db, serviceLog);

        // Suppressed e-mail, and an in-app send to an unknown address: both log a warning.
        await service.NotifyAsync(new NotificationMessage(Address, "Vertraulicher Betreff", "x", SmtpEmailNotificationChannel.Name));
        await service.NotifyAsync(new NotificationMessage("nobody@example.org", "Vertraulicher Betreff", "x", InAppNotificationChannel.Name));

        var lines = serviceLog.Lines.Concat(inAppLog.Lines).ToList();
        var deliveryIds = await _db.NotificationRecords.AsNoTracking().Select(r => r.DeliveryId!).ToListAsync();

        Assert.Equal(2, lines.Count);
        Assert.All(lines, line => Assert.DoesNotContain("@", line));
        Assert.All(lines, line => Assert.DoesNotContain("Vertraulicher Betreff", line));
        Assert.All(deliveryIds, id => Assert.Contains(lines, line => line.Contains(id)));
    }

    private async Task<int> SeedMemberAsync(bool emailInvalid = false)
    {
        var member = new Member
        {
            MemberNumber = "M-1",
            FirstName = "Anna",
            LastName = "Beispiel",
            Email = Address,
            IsActive = true,
            JoinedAt = DateTime.UtcNow,
            EmailInvalid = emailInvalid,
        };
        _db.Members.Add(member);
        await _db.SaveChangesAsync();
        return member.Id;
    }

    private sealed class RecordingChannel(string channelName) : INotificationChannel
    {
        public string ChannelName { get; } = channelName;

        public List<NotificationMessage> Sent { get; } = new();

        public Task<NotificationResult> SendAsync(NotificationMessage message, CancellationToken cancellationToken = default)
        {
            Sent.Add(message);
            return Task.FromResult(new NotificationResult(true, ChannelName, message.Recipient));
        }
    }

    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<string> Lines { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Lines.Add(formatter(state, exception));
    }
}
