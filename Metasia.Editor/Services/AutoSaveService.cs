using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using System;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using Metasia.Editor.Services.Projects;
using Metasia.Editor.Models.Projects;
using Metasia.Editor.Abstractions.States;
using Metasia.Editor.Abstractions.Notification;

namespace Metasia.Editor.Services
{
    /// <summary>
    /// 定期的な自動保存と自動バックアップを行う。
    /// どちらも IProjectSnapshotService を通して書き出す。
    /// 自動保存は本体のプロジェクトファイルを上書きせず、リカバリ用の別ファイルへ書き出す。
    /// </summary>
    public class AutoSaveService : IAutoSaveService, IDisposable
    {
        private readonly ISettingsService _settingsService;
        private readonly IProjectState _projectState;
        private readonly INotificationService _notificationService;
        private readonly IProjectSnapshotService _snapshotService;
        private readonly ILogger<AutoSaveService> _logger;
        private DispatcherTimer? _autoSaveTimer;
        private DispatcherTimer? _backupTimer;
        private bool _isAutoSaving;
        private bool _isBackingUp;
        private bool _disposed;

        public AutoSaveService(
            ISettingsService settingsService,
            IProjectState projectState,
            INotificationService notificationService,
            IProjectSnapshotService snapshotService,
            ILogger<AutoSaveService>? logger = null)
        {
            ArgumentNullException.ThrowIfNull(settingsService);
            ArgumentNullException.ThrowIfNull(projectState);
            ArgumentNullException.ThrowIfNull(notificationService);
            ArgumentNullException.ThrowIfNull(snapshotService);

            _settingsService = settingsService;
            _projectState = projectState;
            _notificationService = notificationService;
            _snapshotService = snapshotService;
            _logger = logger ?? NullLogger<AutoSaveService>.Instance;

            _settingsService.SettingsChanged += OnSettingsChanged;
        }

        public void Start()
        {
            Stop();
            UpdateAutoSaveTimer();
            UpdateBackupTimer();
        }

        public void Stop()
        {
            StopAutoSaveTimer();
            StopBackupTimer();
        }

        public void StartBackup()
        {
            UpdateBackupTimer();
        }

        public void StopBackup()
        {
            StopBackupTimer();
        }

        private void StopBackupTimer()
        {
            if (_backupTimer != null)
            {
                _backupTimer.Tick -= OnBackupTimerTick;
                _backupTimer.Stop();
                _backupTimer = null;
            }
        }

        private void StopAutoSaveTimer()
        {
            if (_autoSaveTimer != null)
            {
                _autoSaveTimer.Tick -= OnAutoSaveTimerTick;
                _autoSaveTimer.Stop();
                _autoSaveTimer = null;
            }
        }

        private void UpdateAutoSaveTimer()
        {
            StopAutoSaveTimer();

            var autoSaveEnabled = _settingsService.CurrentSettings.General.AutoSave;
            if (!autoSaveEnabled)
            {
                return;
            }

            var intervalMinutes = _settingsService.CurrentSettings.General.AutoSaveInterval;
            var interval = TimeSpan.FromMinutes(intervalMinutes);

            _autoSaveTimer = new DispatcherTimer
            {
                Interval = interval
            };
            _autoSaveTimer.Tick += OnAutoSaveTimerTick;
            _autoSaveTimer.Start();
        }

        private void UpdateBackupTimer()
        {
            StopBackup();

            var autoBackupEnabled = _settingsService.CurrentSettings.General.AutoBackup;
            if (!autoBackupEnabled)
            {
                return;
            }

            var intervalMinutes = _settingsService.CurrentSettings.General.AutoBackupInterval;
            var interval = TimeSpan.FromMinutes(intervalMinutes);

            _backupTimer = new DispatcherTimer
            {
                Interval = interval
            };
            _backupTimer.Tick += OnBackupTimerTick;
            _backupTimer.Start();
        }

        private void OnSettingsChanged()
        {
            UpdateAutoSaveTimer();
            UpdateBackupTimer();
        }

        private async void OnAutoSaveTimerTick(object? sender, EventArgs e)
        {
            await AutoSaveNowAsync();
        }

        /// <summary>
        /// 今すぐ自動保存の処理を実行する。タイマーとテストから呼ぶ。
        /// </summary>
        internal async Task AutoSaveNowAsync()
        {
            if (_isAutoSaving)
            {
                return;
            }

            var currentProject = _projectState.CurrentProject;
            if (currentProject == null)
            {
                return;
            }

            if (!_projectState.IsDirty)
            {
                return;
            }

            var projectFilePath = currentProject.ProjectFilePath;
            if (string.IsNullOrEmpty(projectFilePath))
            {
                return;
            }

            _isAutoSaving = true;
            try
            {
                // 本体の .mtpj は上書きせず、リカバリ用の別ファイルへ書き出す。
                // ゲートを待つ間にプロジェクトが切り替わったり保存済みになったりした場合は書き出さない
                string autoSavePath = _snapshotService.GetAutoSaveFilePath(projectFilePath);
                await _snapshotService.SaveSnapshotAsync(autoSavePath, currentProject, requireUnsavedChanges: true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "プロジェクトの自動保存に失敗しました: {ProjectPath}", projectFilePath);
                _notificationService.ShowError(
                    "自動保存失敗",
                    $"プロジェクトの自動保存に失敗しました。\n{ex.Message}"
                );
            }
            finally
            {
                _isAutoSaving = false;
            }
        }

        private async void OnBackupTimerTick(object? sender, EventArgs e)
        {
            await BackupNowAsync();
        }

        /// <summary>
        /// 今すぐ自動バックアップの処理を実行する。タイマーとテストから呼ぶ。
        /// </summary>
        internal async Task BackupNowAsync()
        {
            if (_isBackingUp)
            {
                return;
            }

            var currentProject = _projectState.CurrentProject;
            if (currentProject == null)
            {
                return;
            }

            if (!_projectState.IsDirty)
            {
                return;
            }

            var projectFilePath = currentProject.ProjectFilePath;
            if (string.IsNullOrEmpty(projectFilePath))
            {
                return;
            }

            _isBackingUp = true;
            try
            {
                await CreateBackupAsync(currentProject, projectFilePath);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "プロジェクトの自動バックアップに失敗しました: {ProjectPath}", projectFilePath);
                _notificationService.ShowError(
                    "自動バックアップ失敗",
                    $"プロジェクトの自動バックアップに失敗しました。\n{ex.Message}"
                );
            }
            finally
            {
                _isBackingUp = false;
            }
        }

        private async Task CreateBackupAsync(MetasiaEditorProject project, string projectFilePath)
        {
            var settings = _settingsService.CurrentSettings.General;
            var backupPath = settings.AutoBackupPath;

            if (string.IsNullOrEmpty(backupPath))
            {
                var projectDir = Path.GetDirectoryName(projectFilePath);
                if (string.IsNullOrEmpty(projectDir))
                {
                    return;
                }
                backupPath = Path.Combine(projectDir, "backup");
            }

            if (!Directory.Exists(backupPath))
            {
                Directory.CreateDirectory(backupPath);
            }

            var projectFileName = Path.GetFileNameWithoutExtension(projectFilePath);
            var timestamp = DateTime.Now.ToString("yyyy-MM-dd_HHmmss");
            var backupFileName = $"{projectFileName}_{timestamp}.mtpj";
            var backupFilePath = Path.Combine(backupPath, backupFileName);

            // ゲートを待つ間にプロジェクトが切り替わったり保存済みになったりした場合は書き出さない
            bool written = await _snapshotService.SaveSnapshotAsync(backupFilePath, project, requireUnsavedChanges: true);
            if (!written)
            {
                return;
            }

            CleanupOldBackups(backupPath, projectFileName, settings.AutoBackupMaxCount);
        }

        private void CleanupOldBackups(string backupPath, string projectFileName, int maxCount)
        {
            if (maxCount <= 0)
            {
                return;
            }

            var pattern = $"{projectFileName}_*.mtpj";
            var backupFiles = Directory.GetFiles(backupPath, pattern)
                .OrderBy(f => f)
                .ToList();

            while (backupFiles.Count > maxCount)
            {
                var fileToDelete = backupFiles.First();
                File.Delete(fileToDelete);
                backupFiles.RemoveAt(0);
            }
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _settingsService.SettingsChanged -= OnSettingsChanged;
                    StopAutoSaveTimer();
                    StopBackupTimer();
                }
                _disposed = true;
            }
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
