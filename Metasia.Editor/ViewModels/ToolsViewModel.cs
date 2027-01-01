using Metasia.Editor.Services.Notification;
using Metasia.Editor.Services.Logging;
using Microsoft.Extensions.Logging;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.Editing;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Plugin;
using Metasia.Editor.Services;
using Metasia.Editor.Services.PluginService;
using Metasia.Editor.ViewModels.Tools;
using Metasia.Editor.Views.Behaviors;
using ReactiveUI;

namespace Metasia.Editor.ViewModels
{
    public class ToolsViewModel : ViewModelBase
    {
        public ProjectToolViewModel ProjectToolVM { get; }

        public ObservableCollection<LeftPanePanelItemViewModel> Panels { get; } = [];

        public LeftPanePanelItemViewModel? SelectedPanel
        {
            get => _selectedPanel;
            set => this.RaiseAndSetIfChanged(ref _selectedPanel, value);
        }

        private LeftPanePanelItemViewModel? _selectedPanel;
        private readonly ISettingsService _settingsService;
        private readonly List<LeftPanePanelItemViewModel> _defaultPanelOrder = [];

        public ICommand MovePanelCommand { get; }

        public ToolsViewModel(
            PlayerParentViewModel playerParentViewModel,
            IProjectState projectState,
            ISelectionState selectionState,
            IEditingService editingService,
            IPluginService pluginService,
            ISettingsService settingsService)
        {
            ArgumentNullException.ThrowIfNull(settingsService);
            _settingsService = settingsService;
            MovePanelCommand = ReactiveCommand.Create<ItemReorderRequest>(ExecuteMovePanelCommand);

            ProjectToolVM = new ProjectToolViewModel(playerParentViewModel, projectState, selectionState, editingService);

            Panels.Add(new LeftPanePanelItemViewModel(
                "builtin.project",
                "Project",
                "Project",
                null,
                () => new Views.Tools.ProjectTool
                {
                    DataContext = ProjectToolVM
                }));

            foreach (var panel in pluginService.GetLeftPanePanels())
            {
                Panels.Add(new LeftPanePanelItemViewModel(
                    panel.Id,
                    panel.Title,
                    panel.Tooltip,
                    panel.Icon,
                    panel.CreateView));
            }

            _defaultPanelOrder.AddRange(Panels);
            ApplySavedPanelOrder();
            _settingsService.SettingsChanged += OnSettingsChanged;
            SelectedPanel = Panels.Count > 0 ? Panels[0] : null;
        }

        private void ExecuteMovePanelCommand(ItemReorderRequest request)
        {
            if (request is null)
            {
                return;
            }

            if ((uint)request.OldIndex >= (uint)Panels.Count || (uint)request.NewIndex >= (uint)Panels.Count)
            {
                return;
            }

            MovePanel(request.OldIndex, request.NewIndex);
        }

        private void OnSettingsChanged()
        {
            ApplySavedPanelOrder();
        }

        /// <summary>
        /// パネルをoldIndexからnewIndexへ移動し、並び順を設定へ保存する。
        /// </summary>
        public void MovePanel(int oldIndex, int newIndex)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(oldIndex);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(oldIndex, Panels.Count);
            ArgumentOutOfRangeException.ThrowIfNegative(newIndex);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(newIndex, Panels.Count);

            if (oldIndex == newIndex)
            {
                return;
            }

            Panels.Move(oldIndex, newIndex);
            SavePanelOrder();
        }

        /// <summary>
        /// 保存された並び順を適用する。保存に無いパネルは既定の順で末尾に追加し、
        /// 保存されたIDに対応するパネルが無い場合は無視する。
        /// </summary>
        internal void ApplySavedPanelOrder()
        {
            var savedOrder = _settingsService.CurrentSettings?.Editor?.LeftPanePanelOrder;
            var orderedPanels = new List<LeftPanePanelItemViewModel>(_defaultPanelOrder.Count);
            if (savedOrder is not null)
            {
                foreach (var id in savedOrder)
                {
                    if (string.IsNullOrWhiteSpace(id))
                    {
                        continue;
                    }

                    var panel = _defaultPanelOrder.FirstOrDefault(
                        x => string.Equals(x.Id, id, StringComparison.Ordinal) && !orderedPanels.Contains(x));
                    if (panel is not null)
                    {
                        orderedPanels.Add(panel);
                    }
                }
            }

            foreach (var panel in _defaultPanelOrder)
            {
                if (!orderedPanels.Contains(panel))
                {
                    orderedPanels.Add(panel);
                }
            }

            for (var targetIndex = 0; targetIndex < orderedPanels.Count; targetIndex++)
            {
                var currentIndex = Panels.IndexOf(orderedPanels[targetIndex]);
                if (currentIndex != targetIndex)
                {
                    Panels.Move(currentIndex, targetIndex);
                }
            }
        }

        private void SavePanelOrder()
        {
            var currentSettings = _settingsService.CurrentSettings;
            var editorSettings = currentSettings?.Editor;
            if (currentSettings is null || editorSettings is null)
            {
                return;
            }

            editorSettings.LeftPanePanelOrder = Panels.Select(panel => panel.Id).ToList();
            _settingsService.UpdateSettingsSilent(currentSettings);
        }

        private volatile bool _isDisposed;

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_isDisposed)
            {
                _isDisposed = true;

                _settingsService.SettingsChanged -= OnSettingsChanged;

                foreach (var panel in Panels)
                {
                    try
                    {
                        panel.Dispose();
                    }
                    catch (Exception ex)
                    {
                        // プラグインのControlのDisposeが例外を投げても、残りのパネルは破棄する
                        AppLogging.For(typeof(ToolsViewModel)).LogError(ex, "左ペインのパネルを破棄できませんでした。パネル: {PanelId}", panel.Id);
                    }
                }

                ProjectToolVM.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    public sealed class LeftPanePanelItemViewModel : ReactiveObject, IDisposable
    {
        private Func<Control>? _createView;
        private Control? _content;
        private bool _isDisposed;

        public LeftPanePanelItemViewModel(
            string id,
            string title,
            string tooltip,
            Geometry? icon,
            Func<Control> createView)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentException.ThrowIfNullOrWhiteSpace(title);
            ArgumentException.ThrowIfNullOrWhiteSpace(tooltip);
            ArgumentNullException.ThrowIfNull(createView);

            Id = id;
            Title = title;
            Tooltip = tooltip;
            Icon = icon;
            ShortTitle = title[..1].ToUpperInvariant();
            ShowFallbackText = icon is null;
            _createView = createView;
        }

        public string Id { get; }

        public string Title { get; }

        public string Tooltip { get; }

        public Geometry? Icon { get; }

        public bool HasIcon => Icon is not null;

        public bool ShowFallbackText { get; }

        public string ShortTitle { get; }

        public Control Content
        {
            get
            {
                if (_content is not null)
                {
                    return _content;
                }

                if (_isDisposed || _createView is null)
                {
                    return _content = CreateDisposedView();
                }

                return _content = CreateContent(_createView);
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _createView = null;

            var content = _content;
            _content = null;

            if (content is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }

        private static Control CreateContent(Func<Control> createView)
        {
            try
            {
                return createView() ?? CreateErrorView(new InvalidOperationException("Panel factory returned null."));
            }
            catch (Exception ex)
            {
                return CreateErrorView(ex);
            }
        }

        private static Control CreateDisposedView()
        {
            return new Border
            {
                Padding = new Avalonia.Thickness(12),
                Child = new TextBlock
                {
                    Text = "パネルは終了しました。",
                    TextWrapping = TextWrapping.Wrap
                }
            };
        }

        private static Control CreateErrorView(Exception ex)
        {
            return new Border
            {
                Padding = new Avalonia.Thickness(12),
                Child = new StackPanel
                {
                    Spacing = 8,
                    VerticalAlignment = VerticalAlignment.Top,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = "パネルの読み込みに失敗しました。",
                            FontWeight = FontWeight.SemiBold,
                            TextWrapping = TextWrapping.Wrap
                        },
                        new TextBlock
                        {
                            Text = ex.Message,
                            TextWrapping = TextWrapping.Wrap
                        }
                    }
                }
            };
        }
    }
}

