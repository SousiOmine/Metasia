using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Input;
using Metasia.Core.Objects;
using Metasia.Core.Project;
using Metasia.Core.Render.Cache;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Models.FileSystem;
using Metasia.Editor.Models.Projects;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Abstractions.Events;
using Metasia.Editor.Models.Plugins;
using Metasia.Editor.Models.Settings;
using Metasia.Editor.Plugin;
using Metasia.Editor.Services;
using Metasia.Editor.Services.Editing;
using Metasia.Editor.Services.PluginService;
using Metasia.Editor.ViewModels;
using Metasia.Editor.Views.Behaviors;
using SkiaSharp;

namespace Metasia.Editor.Tests.ViewModels.Tools;

[TestFixture]
public class ToolsViewModelTests
{
    [Test]
    public void Constructor_IncludesBuiltinProjectPanelFirst()
    {
        using var viewModel = CreateToolsViewModel(new FakePluginService());

        Assert.That(viewModel.Panels.Select(x => x.Id).First(), Is.EqualTo("builtin.project"));
    }

    [Test]
    public void ReSelectingPanel_ReusesCreatedControl()
    {
        var pluginService = new FakePluginService();
        var factoryCallCount = 0;
        pluginService.Panels.Add(new LeftPanePanelDefinition(
            "sample.panel",
            "Sample",
            () =>
            {
                factoryCallCount++;
                return new TextBlock { Text = "Plugin Panel" };
            }));

        using var viewModel = CreateToolsViewModel(pluginService);
        var pluginPanel = viewModel.Panels.Single(x => x.Id == "sample.panel");

        viewModel.SelectedPanel = pluginPanel;
        var firstContent = pluginPanel.Content;

        viewModel.SelectedPanel = viewModel.Panels[0];
        viewModel.SelectedPanel = pluginPanel;
        var secondContent = pluginPanel.Content;

        Assert.Multiple(() =>
        {
            Assert.That(factoryCallCount, Is.EqualTo(1));
            Assert.That(secondContent, Is.SameAs(firstContent));
        });
    }

    [Test]
    public void Constructor_AppliesSavedPanelOrder()
    {
        var pluginService = new FakePluginService();
        AddPanels(pluginService, "sample.a", "sample.b", "sample.c");
        var settingsService = new FakeSettingsService();
        settingsService.CurrentSettings.Editor.LeftPanePanelOrder = ["sample.c", "builtin.project", "sample.a"];

        using var viewModel = CreateToolsViewModel(pluginService, settingsService);

        Assert.That(
            viewModel.Panels.Select(x => x.Id),
            Is.EqualTo(new[] { "sample.c", "builtin.project", "sample.a", "sample.b" }));
    }

    [Test]
    public void Constructor_IgnoresUnknownIdsAndAppendsUnlistedPanelsInDefaultOrder()
    {
        var pluginService = new FakePluginService();
        AddPanels(pluginService, "sample.a", "sample.b", "sample.c");
        var settingsService = new FakeSettingsService();
        settingsService.CurrentSettings.Editor.LeftPanePanelOrder = ["missing.panel", "sample.c"];

        using var viewModel = CreateToolsViewModel(pluginService, settingsService);

        Assert.That(
            viewModel.Panels.Select(x => x.Id),
            Is.EqualTo(new[] { "sample.c", "builtin.project", "sample.a", "sample.b" }));
    }

    [Test]
    public void Constructor_IgnoresDuplicateAndBlankIdsInSavedOrder()
    {
        var pluginService = new FakePluginService();
        AddPanels(pluginService, "sample.a", "sample.b");
        var settingsService = new FakeSettingsService();
        settingsService.CurrentSettings.Editor.LeftPanePanelOrder = ["sample.b", "", "sample.b", "sample.a"];

        using var viewModel = CreateToolsViewModel(pluginService, settingsService);

        Assert.That(
            viewModel.Panels.Select(x => x.Id),
            Is.EqualTo(new[] { "sample.b", "sample.a", "builtin.project" }));
    }

    [Test]
    public void MovePanel_MovesPanelAndSavesOrder()
    {
        var pluginService = new FakePluginService();
        AddPanels(pluginService, "sample.a", "sample.b");
        var settingsService = new FakeSettingsService();
        using var viewModel = CreateToolsViewModel(pluginService, settingsService);
        var selectedPanel = viewModel.SelectedPanel;

        viewModel.MovePanel(0, 2);

        Assert.Multiple(() =>
        {
            Assert.That(
                viewModel.Panels.Select(x => x.Id),
                Is.EqualTo(new[] { "sample.a", "sample.b", "builtin.project" }));
            Assert.That(
                settingsService.CurrentSettings.Editor.LeftPanePanelOrder,
                Is.EqualTo(new[] { "sample.a", "sample.b", "builtin.project" }));
            Assert.That(settingsService.UpdateSettingsSilentCount, Is.EqualTo(1));
            Assert.That(viewModel.SelectedPanel, Is.SameAs(selectedPanel));
        });
    }

    [Test]
    public void MovePanel_SameIndexDoesNotSave()
    {
        var settingsService = new FakeSettingsService();
        using var viewModel = CreateToolsViewModel(new FakePluginService(), settingsService);

        viewModel.MovePanel(0, 0);

        Assert.That(settingsService.UpdateSettingsSilentCount, Is.Zero);
    }

    [Test]
    public void MovePanel_OutOfRangeThrows()
    {
        using var viewModel = CreateToolsViewModel(new FakePluginService());

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => viewModel.MovePanel(-1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => viewModel.MovePanel(0, viewModel.Panels.Count));
            Assert.Throws<ArgumentOutOfRangeException>(() => viewModel.MovePanel(viewModel.Panels.Count, 0));
        });
    }

    [Test]
    public void MovePanelCommand_MovesPanelAndSavesOrder()
    {
        var pluginService = new FakePluginService();
        AddPanels(pluginService, "sample.a", "sample.b");
        var settingsService = new FakeSettingsService();
        using var viewModel = CreateToolsViewModel(pluginService, settingsService);

        viewModel.MovePanelCommand.Execute(new ItemReorderRequest(1, 0));

        Assert.Multiple(() =>
        {
            Assert.That(
                viewModel.Panels.Select(x => x.Id),
                Is.EqualTo(new[] { "sample.a", "builtin.project", "sample.b" }));
            Assert.That(
                settingsService.CurrentSettings.Editor.LeftPanePanelOrder,
                Is.EqualTo(new[] { "sample.a", "builtin.project", "sample.b" }));
        });
    }

    [Test]
    public void MovePanel_NegativeNewIndexThrows()
    {
        using var viewModel = CreateToolsViewModel(new FakePluginService());

        Assert.Throws<ArgumentOutOfRangeException>(() => viewModel.MovePanel(0, -1));
    }

    [Test]
    public void Constructor_IgnoresWhitespaceAndNullIdsInSavedOrder()
    {
        var pluginService = new FakePluginService();
        AddPanels(pluginService, "sample.a", "sample.b");
        var settingsService = new FakeSettingsService();
        settingsService.CurrentSettings.Editor.LeftPanePanelOrder = ["   ", null!, "sample.b"];

        using var viewModel = CreateToolsViewModel(pluginService, settingsService);

        Assert.That(
            viewModel.Panels.Select(x => x.Id),
            Is.EqualTo(new[] { "sample.b", "builtin.project", "sample.a" }));
    }

    [Test]
    public void Constructor_DoesNotSaveRestoredOrderAndSelectsFirstPanel()
    {
        var pluginService = new FakePluginService();
        AddPanels(pluginService, "sample.a", "sample.b");
        var settingsService = new FakeSettingsService();
        settingsService.CurrentSettings.Editor.LeftPanePanelOrder = ["sample.b", "sample.a"];

        using var viewModel = CreateToolsViewModel(pluginService, settingsService);

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.SelectedPanel?.Id, Is.EqualTo("sample.b"));
            Assert.That(settingsService.UpdateSettingsSilentCount, Is.Zero);
        });
    }

    [Test]
    public void MovePanel_ThenNewViewModel_RestoresSavedOrder()
    {
        var pluginService = new FakePluginService();
        AddPanels(pluginService, "sample.a", "sample.b", "sample.c");
        var settingsService = new FakeSettingsService();

        using (var first = CreateToolsViewModel(pluginService, settingsService))
        {
            first.MovePanel(1, 3);
        }

        using var second = CreateToolsViewModel(pluginService, settingsService);

        Assert.Multiple(() =>
        {
            Assert.That(
                second.Panels.Select(x => x.Id),
                Is.EqualTo(new[] { "builtin.project", "sample.b", "sample.c", "sample.a" }));
            Assert.That(settingsService.UpdateSettingsSilentCount, Is.EqualTo(1));
        });
    }

    [Test]
    public void MovePanel_SavesSerializedOrder()
    {
        var pluginService = new FakePluginService();
        AddPanels(pluginService, "sample.a", "sample.b");
        var settingsService = new FakeSettingsService();
        using var viewModel = CreateToolsViewModel(pluginService, settingsService);

        viewModel.MovePanel(2, 0);

        var saved = JsonSerializer.Deserialize<EditorSettings>(settingsService.LastSavedSettingsJson!);
        Assert.That(
            saved!.Editor.LeftPanePanelOrder,
            Is.EqualTo(new[] { "sample.b", "builtin.project", "sample.a" }));
    }

    [Test]
    public void SettingsChanged_ReappliesSavedOrderWithoutSaving()
    {
        var pluginService = new FakePluginService();
        AddPanels(pluginService, "sample.a", "sample.b");
        var settingsService = new FakeSettingsService();
        using var viewModel = CreateToolsViewModel(pluginService, settingsService);

        settingsService.CurrentSettings.Editor.LeftPanePanelOrder = ["sample.b", "sample.a"];
        settingsService.RaiseSettingsChanged();

        Assert.Multiple(() =>
        {
            Assert.That(
                viewModel.Panels.Select(x => x.Id),
                Is.EqualTo(new[] { "sample.b", "sample.a", "builtin.project" }));
            Assert.That(settingsService.UpdateSettingsSilentCount, Is.Zero);
        });
    }

    [Test]
    public void SettingsChanged_WithEmptyOrder_RestoresDefaultOrder()
    {
        var pluginService = new FakePluginService();
        AddPanels(pluginService, "sample.a", "sample.b");
        var settingsService = new FakeSettingsService();
        using var viewModel = CreateToolsViewModel(pluginService, settingsService);
        viewModel.MovePanel(0, 2);

        settingsService.CurrentSettings.Editor.LeftPanePanelOrder = [];
        settingsService.RaiseSettingsChanged();

        Assert.That(
            viewModel.Panels.Select(x => x.Id),
            Is.EqualTo(new[] { "builtin.project", "sample.a", "sample.b" }));
    }

    [Test]
    public void MovePanelCommand_OutOfRange_DoesNotThrowOrChange()
    {
        var settingsService = new FakeSettingsService();
        using var viewModel = CreateToolsViewModel(new FakePluginService(), settingsService);

        Assert.DoesNotThrow(() => viewModel.MovePanelCommand.Execute(new ItemReorderRequest(0, 99)));

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.Panels.Select(x => x.Id), Is.EqualTo(new[] { "builtin.project" }));
            Assert.That(settingsService.UpdateSettingsSilentCount, Is.Zero);
        });
    }

    [Test]
    public void Dispose_DisposesCreatedPanelControlOnce()
    {
        var pluginService = new FakePluginService();
        var control = new DisposableControl();
        pluginService.Panels.Add(new LeftPanePanelDefinition("sample.panel", "Sample", () => control));
        var viewModel = CreateToolsViewModel(pluginService);
        var panel = viewModel.Panels.Single(x => x.Id == "sample.panel");
        _ = panel.Content;

        viewModel.Dispose();
        viewModel.Dispose();

        Assert.That(control.DisposeCount, Is.EqualTo(1));
    }

    [Test]
    public void Dispose_DoesNotCreateUnopenedPanelControl()
    {
        var pluginService = new FakePluginService();
        var factoryCallCount = 0;
        pluginService.Panels.Add(new LeftPanePanelDefinition(
            "sample.panel",
            "Sample",
            () =>
            {
                factoryCallCount++;
                return new DisposableControl();
            }));
        var viewModel = CreateToolsViewModel(pluginService);

        viewModel.Dispose();

        Assert.That(factoryCallCount, Is.Zero);
    }

    [Test]
    public void Content_AfterDispose_DoesNotCallFactoryAgain()
    {
        var pluginService = new FakePluginService();
        var factoryCallCount = 0;
        var control = new DisposableControl();
        pluginService.Panels.Add(new LeftPanePanelDefinition(
            "sample.panel",
            "Sample",
            () =>
            {
                factoryCallCount++;
                return control;
            }));
        var viewModel = CreateToolsViewModel(pluginService);
        var panel = viewModel.Panels.Single(x => x.Id == "sample.panel");
        _ = panel.Content;

        viewModel.Dispose();
        var contentAfterDispose = panel.Content;

        Assert.Multiple(() =>
        {
            Assert.That(factoryCallCount, Is.EqualTo(1));
            Assert.That(control.DisposeCount, Is.EqualTo(1));
            Assert.That(contentAfterDispose, Is.Not.SameAs(control));
        });
    }

    [Test]
    public void Dispose_WhenPanelControlDisposeThrows_StillDisposesOtherPanels()
    {
        var pluginService = new FakePluginService();
        var remainingControl = new DisposableControl();
        pluginService.Panels.Add(new LeftPanePanelDefinition("sample.throwing", "Throwing", () => new ThrowingDisposableControl()));
        pluginService.Panels.Add(new LeftPanePanelDefinition("sample.remaining", "Remaining", () => remainingControl));
        var viewModel = CreateToolsViewModel(pluginService);
        _ = viewModel.Panels.Single(x => x.Id == "sample.throwing").Content;
        _ = viewModel.Panels.Single(x => x.Id == "sample.remaining").Content;

        Assert.DoesNotThrow(() => viewModel.Dispose());
        Assert.That(remainingControl.DisposeCount, Is.EqualTo(1));
    }

    [Test]
    public void Dispose_AfterUnopenedPanel_ContentDoesNotCallFactory()
    {
        var pluginService = new FakePluginService();
        var factoryCallCount = 0;
        pluginService.Panels.Add(new LeftPanePanelDefinition(
            "sample.panel",
            "Sample",
            () =>
            {
                factoryCallCount++;
                return new DisposableControl();
            }));
        var viewModel = CreateToolsViewModel(pluginService);
        var panel = viewModel.Panels.Single(x => x.Id == "sample.panel");

        viewModel.Dispose();
        var contentAfterDispose = panel.Content;

        Assert.Multiple(() =>
        {
            Assert.That(factoryCallCount, Is.Zero);
            Assert.That(contentAfterDispose, Is.Not.Null);
        });
    }

    private sealed class ThrowingDisposableControl : Control, IDisposable
    {
        public void Dispose()
        {
            throw new InvalidOperationException("dispose failed");
        }
    }

    private sealed class DisposableControl : Control, IDisposable
    {
        public int DisposeCount { get; private set; }

        public void Dispose()
        {
            DisposeCount++;
        }
    }

    private static void AddPanels(FakePluginService pluginService, params string[] ids)
    {
        foreach (var id in ids)
        {
            pluginService.Panels.Add(new LeftPanePanelDefinition(
                id,
                id,
                () => new TextBlock { Text = id }));
        }
    }

    private static ToolsViewModel CreateToolsViewModel(FakePluginService pluginService, FakeSettingsService? settingsService = null)
    {
        var selectionState = new SelectionState();
        var projectState = new ProjectState();
        var editCommandManager = new EditCommandManager(projectState);
        var playbackState = new FakePlaybackState();
        var timelineViewStateStore = new TimelineViewStateStore();
        var playerFactory = new FakePlayerViewModelFactory(selectionState, playbackState, projectState, editCommandManager, new EditingService(editCommandManager, projectState, new Metasia.Core.Xml.TypeRegistry()));

        var playerParent = new PlayerParentViewModel(
            new FakeKeyBindingService(),
            playerFactory,
            projectState,
            playbackState,
            timelineViewStateStore,
            new EditingService(editCommandManager, projectState, new Metasia.Core.Xml.TypeRegistry()),
            selectionState);

        var project = CreateProject(new TimelineObject("RootTimeline"));
        projectState.LoadProjectAsync(project).GetAwaiter().GetResult();

        return new ToolsViewModel(playerParent, projectState, selectionState, new EditingService(editCommandManager, projectState, new Metasia.Core.Xml.TypeRegistry()), pluginService, settingsService ?? new FakeSettingsService());
    }

    private static MetasiaEditorProject CreateProject(params TimelineObject[] timelines)
    {
        var project = new MetasiaEditorProject(
            new DirectoryEntity(Path.GetTempPath()),
            new MetasiaProjectFile
            {
                Framerate = 60,
                Resolution = new VideoResolution { Width = 1920, Height = 1080 }
            });

        foreach (var timeline in timelines)
        {
            project.Timelines.Add(timeline);
        }

        return project;
    }

    private sealed class FakeSettingsService : ISettingsService
    {
        public EditorSettings CurrentSettings { get; private set; } = new();
        public int UpdateSettingsSilentCount { get; private set; }
        public string? LastSavedSettingsJson { get; private set; }
        public event Action? SettingsChanged;

        public void RaiseSettingsChanged()
        {
            SettingsChanged?.Invoke();
        }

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
            LastSavedSettingsJson = JsonSerializer.Serialize(settings);
            UpdateSettingsSilentCount++;
        }

        public void NotifySettingsChanged()
        {
            SettingsChanged?.Invoke();
        }
    }

    private sealed class FakePluginService : IPluginService
    {
        private readonly List<IEditorPlugin> _editorPlugins = [];
        public IReadOnlyList<IEditorPlugin> EditorPlugins => _editorPlugins;
        public List<IMediaInputPlugin> MediaInputPlugins { get; } = [];
        public IReadOnlyList<PluginTypeInfo> PluginClipTypes { get; } = [];
        public IReadOnlyList<PluginTypeInfo> PluginVisualEffectTypes { get; } = [];
        public IReadOnlyList<PluginTypeInfo> PluginAudioEffectTypes { get; } = [];
        public IReadOnlyList<PluginIdentity> DetectedPlugins { get; } = [];
        public List<LeftPanePanelDefinition> Panels { get; } = [];

        public Task<IEnumerable<IEditorPlugin>> LoadPluginsAsync()
        {
            return Task.FromResult<IEnumerable<IEditorPlugin>>(_editorPlugins);
        }

        public IEnumerable<LeftPanePanelDefinition> GetLeftPanePanels()
        {
            return Panels;
        }

        public IEnumerable<IPluginSettingsProvider> GetSettingsProviders()
        {
            return [];
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakePlayerViewModelFactory : IPlayerViewModelFactory
    {
        private readonly ISelectionState _selectionState;
        private readonly IPlaybackState _playbackState;
        private readonly IProjectState _projectState;
        private readonly IEditCommandManager _editCommandManager;
        private readonly Metasia.Editor.Abstractions.Editing.IEditingService _editingService;

        public FakePlayerViewModelFactory(
            ISelectionState selectionState,
            IPlaybackState playbackState,
            IProjectState projectState,
            IEditCommandManager editCommandManager,
            Metasia.Editor.Abstractions.Editing.IEditingService editingService)
        {
            _selectionState = selectionState;
            _playbackState = playbackState;
            _projectState = projectState;
            _editCommandManager = editCommandManager;
            _editingService = editingService;
        }

        public PlayerViewModel Create(TimelineObject timeline, ProjectInfo projectInfo)
        {
            return new PlayerViewModel(timeline, projectInfo, _selectionState, _playbackState, _projectState, _editingService);
        }
    }

    private sealed class FakeKeyBindingService : IKeyBindingService
    {
        public void ApplyKeyBindings(Window target)
        {
        }

        public void RegisterCommand(string commandId, System.Windows.Input.ICommand command)
        {
        }

        public bool UnregisterCommand(string commandId)
        {
            return true;
        }

        public void ClearCommands()
        {
        }

        public void RefreshKeyBindings()
        {
        }

        public KeyModifiers? GetModifierForAction(string actionId)
        {
            return null;
        }

        public bool IsModifierKeyPressed(KeyModifiers modifier, KeyModifiers currentModifiers)
        {
            return false;
        }

        public void SaveKeyBindings()
        {
        }
    }
}
