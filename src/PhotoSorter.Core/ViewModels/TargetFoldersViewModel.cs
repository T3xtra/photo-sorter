using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PhotoSorter.Core.Localization;
using PhotoSorter.Core.Models;
using PhotoSorter.Core.Services.Abstractions;

namespace PhotoSorter.Core.ViewModels;

/// <summary>
/// ViewModel for the "Zielordner" settings tab: choosing all four sort targets (left optionally
/// trash; right/up/down real folders only). Moved out of the toolbar (Roadmap Phase 17 follow-up
/// UI cleanup) into Settings, since picking a target folder is an occasional setup action, not
/// something that needs to stay one click away during active sorting. Constructed fresh each
/// time the Settings dialog opens (see <see cref="ISettingsDialogService"/>), consistent with
/// <see cref="SettingsViewModel"/>/<see cref="HotkeyBindingViewModel"/> - its displayed state is
/// always driven reactively from <see cref="IProjectService"/>, so freshness only matters for
/// consistency with those siblings, not correctness.
/// </summary>
public sealed partial class TargetFoldersViewModel : ViewModelBase
{
    private readonly IFolderPickerService _folderPicker;
    private readonly IProjectService _projectService;
    private readonly ISettingsService _settingsService;

    [ObservableProperty]
    private string _leftTargetDisplay = string.Empty;

    [ObservableProperty]
    private string _rightTargetDisplay = string.Empty;

    [ObservableProperty]
    private string _upTargetDisplay = string.Empty;

    [ObservableProperty]
    private string _downTargetDisplay = string.Empty;

    public TargetFoldersViewModel(IFolderPickerService folderPicker, IProjectService projectService, ISettingsService settingsService)
    {
        _folderPicker = folderPicker;
        _projectService = projectService;
        _settingsService = settingsService;

        _projectService.TargetsChanged += (_, _) => UpdateTargetDisplays();
        _projectService.ProjectChanged += (_, _) => UpdateTargetDisplays();
        UpdateTargetDisplays();
    }

    /// <summary>The left target may be the trash (SoftwareDesign.md), so it has no folder dialog on its own.</summary>
    [RelayCommand]
    private void SelectLeftTargetTrash()
    {
        _projectService.SetTarget(SortAction.Left, TargetFolder.Trash());
        _settingsService.Current.LastLeftTargetIsTrash = true;
        _settingsService.Current.LastLeftTargetPath = null;
        _ = _settingsService.SaveAsync();
    }

    [RelayCommand]
    private async Task SelectLeftTargetFolderAsync()
    {
        var path = await _folderPicker.PickFolderAsync(Localizer.Instance.Texts.PickLeftTarget, _settingsService.Current.LastLeftTargetPath);
        if (path is not null)
        {
            _projectService.SetTarget(SortAction.Left, TargetFolder.At(path));
            _settingsService.Current.LastLeftTargetIsTrash = false;
            _settingsService.Current.LastLeftTargetPath = path;
            _ = _settingsService.SaveAsync();
        }
    }

    [RelayCommand]
    private async Task SelectRightTargetAsync()
    {
        var path = await _folderPicker.PickFolderAsync(Localizer.Instance.Texts.PickRightTarget, _settingsService.Current.LastRightTargetPath);
        if (path is not null)
        {
            _projectService.SetTarget(SortAction.Right, TargetFolder.At(path));
            _settingsService.Current.LastRightTargetPath = path;
            _ = _settingsService.SaveAsync();
        }
    }

    [RelayCommand]
    private async Task SelectUpTargetAsync()
    {
        var path = await _folderPicker.PickFolderAsync(Localizer.Instance.Texts.PickUpTarget, _settingsService.Current.LastUpTargetPath);
        if (path is not null)
        {
            _projectService.SetTarget(SortAction.Up, TargetFolder.At(path));
            _settingsService.Current.LastUpTargetPath = path;
            _ = _settingsService.SaveAsync();
        }
    }

    [RelayCommand]
    private async Task SelectDownTargetAsync()
    {
        var path = await _folderPicker.PickFolderAsync(Localizer.Instance.Texts.PickDownTarget, _settingsService.Current.LastDownTargetPath);
        if (path is not null)
        {
            _projectService.SetTarget(SortAction.Down, TargetFolder.At(path));
            _settingsService.Current.LastDownTargetPath = path;
            _ = _settingsService.SaveAsync();
        }
    }

    internal void UpdateTargetDisplays()
    {
        LeftTargetDisplay = Describe(_projectService.Current.LeftTarget);
        RightTargetDisplay = Describe(_projectService.Current.RightTarget);
        UpTargetDisplay = Describe(_projectService.Current.UpTarget);
        DownTargetDisplay = Describe(_projectService.Current.DownTarget);
    }

    private static string Describe(TargetFolder? target) => target switch
    {
        null => Localizer.Instance.Texts.NotSelected,
        { IsTrash: true } => Localizer.Instance.Texts.Trash,
        _ => target.Path!,
    };
}
