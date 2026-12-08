using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Metasia.Core.Encode;
using Metasia.Core.Project;
using Metasia.Core.Render;
using Metasia.Editor.Abstractions.Notification;
using Metasia.Editor.Models.Media;
using Metasia.Editor.Models.Settings;
using Metasia.Editor.Services;
using Metasia.Editor.Services.Notification;

namespace Metasia.Editor.Tests.Services;

[TestFixture]
public class EncodeServiceTests
{
    [Test]
    public void Constructor_DefaultsConcurrentEncodeCountToTwo()
    {
        var service = new EncodeService(new FakeNotificationService());

        Assert.That(service.ConcurrentEncodeCount, Is.EqualTo(2));
    }

    [Test]
    public void Constructor_ReadsConcurrentEncodeCountFromSettings()
    {
        var settings = new FakeSettingsService();
        settings.CurrentSettings.Editor.MaxConcurrentEncodes = 3;

        var service = new EncodeService(new FakeNotificationService(), settings);

        Assert.That(service.ConcurrentEncodeCount, Is.EqualTo(3));
    }

    [Test]
    public void Constructor_ClampsConcurrentEncodeCountToAtLeastOne()
    {
        var settings = new FakeSettingsService();
        settings.CurrentSettings.Editor.MaxConcurrentEncodes = 0;

        var service = new EncodeService(new FakeNotificationService(), settings);

        Assert.That(service.ConcurrentEncodeCount, Is.EqualTo(1));
    }

    [Test]
    public void QueueEncode_StartsUpToConcurrentLimit()
    {
        var service = new EncodeService(new FakeNotificationService());
        var first = new FakeEncoder("first");
        var second = new FakeEncoder("second");
        var third = new FakeEncoder("third");

        service.QueueEncode(first, CreateMetadata(first));
        service.QueueEncode(second, CreateMetadata(second));
        service.QueueEncode(third, CreateMetadata(third));

        Assert.That(first.Status, Is.EqualTo(IEncoder.EncoderState.Encoding));
        Assert.That(second.Status, Is.EqualTo(IEncoder.EncoderState.Encoding));
        Assert.That(third.Status, Is.EqualTo(IEncoder.EncoderState.Waiting));
        Assert.That(first.StartCount, Is.EqualTo(1));
        Assert.That(second.StartCount, Is.EqualTo(1));
        Assert.That(third.StartCount, Is.EqualTo(0));
    }

    [Test]
    public void CompletingJob_StartsNextWaitingJob()
    {
        var service = new EncodeService(new FakeNotificationService());
        var first = new FakeEncoder("first");
        var second = new FakeEncoder("second");
        var third = new FakeEncoder("third");

        service.QueueEncode(first, CreateMetadata(first));
        service.QueueEncode(second, CreateMetadata(second));
        service.QueueEncode(third, CreateMetadata(third));

        first.Complete();

        Assert.That(third.Status, Is.EqualTo(IEncoder.EncoderState.Encoding));
        Assert.That(third.StartCount, Is.EqualTo(1));
    }

    [Test]
    public async Task Completion_RecordsSessionLogAndRemovesEncoder()
    {
        var service = new EncodeService(new FakeNotificationService());
        var encoder = new FakeEncoder("encoder");
        var metadata = new EncodeJobMetadata("Encoder", "plugin.id", "timeline-1", DateTimeOffset.Now.AddSeconds(-5));

        service.QueueEncode(encoder, metadata);
        encoder.Complete();

        Assert.That(service.Encoders, Is.Empty);
        Assert.That(service.SessionLog, Has.Count.EqualTo(1));

        var entry = service.SessionLog[0];
        Assert.That(entry.EncoderName, Is.EqualTo("Encoder"));
        Assert.That(entry.PluginIdentifier, Is.EqualTo("plugin.id"));
        Assert.That(entry.TimelineId, Is.EqualTo("timeline-1"));
        Assert.That(entry.OutputPath, Is.EqualTo(encoder.OutputPath));
        Assert.That(entry.Result, Is.EqualTo(IEncoder.EncoderState.Completed));
        Assert.That(entry.ErrorMessage, Is.Null);
        Assert.That(entry.FinishedAt, Is.GreaterThanOrEqualTo(entry.StartedAt));

        await WaitUntilAsync(() => encoder.DisposeAsyncCalled);
        Assert.That(encoder.DisposeAsyncCalled, Is.True);
    }

    [Test]
    public async Task Failure_RecordsErrorMessageAndDisposesEncoder()
    {
        var service = new EncodeService(new FakeNotificationService());
        var encoder = new FakeEncoder("encoder");

        service.QueueEncode(encoder, CreateMetadata(encoder));
        encoder.Fail(new InvalidOperationException("boom"));

        Assert.That(service.Encoders, Is.Empty);
        Assert.That(service.SessionLog, Has.Count.EqualTo(1));
        Assert.That(service.SessionLog[0].Result, Is.EqualTo(IEncoder.EncoderState.Failed));
        Assert.That(service.SessionLog[0].ErrorMessage, Is.EqualTo("boom"));

        await WaitUntilAsync(() => encoder.DisposeAsyncCalled);
        Assert.That(encoder.DisposeAsyncCalled, Is.True);
    }

    [Test]
    public void CancelWaitingJob_RecordsCanceledAndRemovesFromQueue()
    {
        var settings = new FakeSettingsService();
        settings.CurrentSettings.Editor.MaxConcurrentEncodes = 1;
        var service = new EncodeService(new FakeNotificationService(), settings);
        var running = new FakeEncoder("running");
        var waiting = new FakeEncoder("waiting");

        service.QueueEncode(running, CreateMetadata(running));
        service.QueueEncode(waiting, CreateMetadata(waiting));

        Assert.That(waiting.Status, Is.EqualTo(IEncoder.EncoderState.Waiting));

        service.Cancel(waiting);

        Assert.That(service.Encoders, Has.Count.EqualTo(1));
        Assert.That(service.Encoders[0], Is.SameAs(running));
        Assert.That(service.SessionLog, Has.Count.EqualTo(1));
        Assert.That(service.SessionLog[0].Result, Is.EqualTo(IEncoder.EncoderState.Canceled));
    }

    [Test]
    public void ClearQueue_CancelsWaitingJobs()
    {
        var settings = new FakeSettingsService();
        settings.CurrentSettings.Editor.MaxConcurrentEncodes = 1;
        var service = new EncodeService(new FakeNotificationService(), settings);
        var running = new FakeEncoder("running");
        var waiting = new FakeEncoder("waiting");

        service.QueueEncode(running, CreateMetadata(running));
        service.QueueEncode(waiting, CreateMetadata(waiting));

        service.ClearQueue();

        Assert.That(waiting.Status, Is.EqualTo(IEncoder.EncoderState.Canceled));
        Assert.That(service.SessionLog.Any(entry => entry.EncoderName == "waiting"), Is.True);
    }

    private static EncodeJobMetadata CreateMetadata(FakeEncoder encoder)
    {
        return new EncodeJobMetadata(encoder.Name, "test.plugin", "timeline", DateTimeOffset.Now);
    }

    private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMilliseconds = 3000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMilliseconds);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }
    }

    private sealed class FakeEncoder : IEditorEncoder, IEncoderFailureInfo, IAsyncDisposable
    {
        public string Name { get; }
        public string[] SupportedExtensions { get; } = ["*.mp4"];
        public string OutputPath { get; private set; } = Path.Combine(Path.GetTempPath(), "output.mp4");
        public IRenderSurfaceFactory? SurfaceFactory { get; set; }
        public double ProgressRate { get; private set; }
        public IEncoder.EncoderState Status { get; private set; } = IEncoder.EncoderState.Waiting;
        public Exception? LastError { get; private set; }
        public int StartCount { get; private set; }
        public bool DisposeAsyncCalled { get; private set; }

        public event EventHandler<EventArgs> StatusChanged = delegate { };
        public event EventHandler<EventArgs> EncodeStarted = delegate { };
        public event EventHandler<EventArgs> EncodeCompleted = delegate { };
        public event EventHandler<EventArgs> EncodeFailed = delegate { };

        public FakeEncoder(string name)
        {
            Name = name;
        }

        public void Initialize(EncodeRequest request)
        {
            OutputPath = request.OutputPath;
        }

        public void Start()
        {
            StartCount++;
            Status = IEncoder.EncoderState.Encoding;
            StatusChanged.Invoke(this, EventArgs.Empty);
        }

        public void CancelRequest()
        {
            if (Status is IEncoder.EncoderState.Waiting or IEncoder.EncoderState.Encoding)
            {
                Status = IEncoder.EncoderState.Canceled;
                StatusChanged.Invoke(this, EventArgs.Empty);
            }
        }

        public void Complete()
        {
            Status = IEncoder.EncoderState.Completed;
            StatusChanged.Invoke(this, EventArgs.Empty);
            EncodeCompleted.Invoke(this, EventArgs.Empty);
        }

        public void Fail(Exception exception)
        {
            LastError = exception;
            Status = IEncoder.EncoderState.Failed;
            StatusChanged.Invoke(this, EventArgs.Empty);
            EncodeFailed.Invoke(this, EventArgs.Empty);
        }

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync()
        {
            DisposeAsyncCalled = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FakeNotificationService : INotificationService
    {
        public IReadOnlyList<NotificationItem> Notifications => [];

        public event EventHandler<NotificationItem>? NewNotification;
        public event EventHandler<NotificationItem>? NotificationRemoved;

        public void Show(string title, string message, NotificationSeverity severity = NotificationSeverity.Info, Action? onClick = null)
        {
        }

        public void ShowInfo(string title, string message, Action? onClick = null)
        {
        }

        public void ShowSuccess(string title, string message, Action? onClick = null)
        {
        }

        public void ShowWarning(string title, string message, Action? onClick = null)
        {
        }

        public void ShowError(string title, string message, Action? onClick = null)
        {
        }

        public void Remove(NotificationItem notification)
        {
        }

        public void Clear()
        {
        }
    }

    private sealed class FakeSettingsService : ISettingsService
    {
        public EditorSettings CurrentSettings { get; private set; } = new();
        public event Action? SettingsChanged;

        public Task LoadAsync() => Task.CompletedTask;
        public Task SaveAsync() => Task.CompletedTask;

        public void UpdateSettings(EditorSettings settings)
        {
            CurrentSettings = settings;
            SettingsChanged?.Invoke();
        }

        public Task UpdateSettingsAsync(EditorSettings settings)
        {
            UpdateSettings(settings);
            return Task.CompletedTask;
        }

        public void UpdateSettingsSilent(EditorSettings settings)
        {
            CurrentSettings = settings;
        }

        public void NotifySettingsChanged()
        {
            SettingsChanged?.Invoke();
        }
    }
}
