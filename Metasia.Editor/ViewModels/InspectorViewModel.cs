using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using ReactiveUI;
using Metasia.Editor.ViewModels.Inspector;
using Metasia.Core.Objects;
using Metasia.Editor.Models;
using Metasia.Editor.Abstractions.EditCommands;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Abstractions.Events;

namespace Metasia.Editor.ViewModels
{
    public class InspectorViewModel : ViewModelBase
    {
        public ObservableCollection<ClipSettingPaneViewModel> ClipSettingPanes { get; set; } = new();

        private string _testCharacters = String.Empty;
        private readonly ISelectionState _selectionState;
        private readonly IProjectState _projectState;
        private readonly IClipSettingPaneViewModelFactory _clipSettingPaneViewModelFactory;
        public InspectorViewModel(ISelectionState selectionState, IProjectState projectState, IClipSettingPaneViewModelFactory clipSettingPaneViewModelFactory)
        {
            ArgumentNullException.ThrowIfNull(selectionState);
            ArgumentNullException.ThrowIfNull(projectState);
            ArgumentNullException.ThrowIfNull(clipSettingPaneViewModelFactory);
            _selectionState = selectionState;
            _projectState = projectState;
            _clipSettingPaneViewModelFactory = clipSettingPaneViewModelFactory;
            _selectionState.SelectionChanged += OnSelectionChanged;
        }

        private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (e.SelectedClips.Count > 0)
            {
                ClipSettingPanes.Clear();
                var clipSettingPaneViewModel = _clipSettingPaneViewModelFactory.Create();
                clipSettingPaneViewModel.TargetObject = e.SelectedClips.FirstOrDefault();
                ClipSettingPanes.Add(clipSettingPaneViewModel);
            }
            else
            {
                ClipSettingPanes.Clear();
            }
        }
    }
}

