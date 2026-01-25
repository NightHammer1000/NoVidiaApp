using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NoVidiaApp.Core.Models;
using NoVidiaApp.Core.Models.Retro;
using NoVidiaApp.Core.Services;

namespace NoVidiaApp.ViewModels;

public partial class RetroViewModel : ViewModelBase
{
    private readonly IRetroToolService _retroToolService;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    private bool _isError;

    [ObservableProperty]
    private RetroTool _selectedTool;

    [ObservableProperty]
    private double _downloadProgressValue;

    [ObservableProperty]
    private string _downloadProgressText = string.Empty;

    [ObservableProperty]
    private bool _isDownloading;

    public ObservableCollection<RetroToolVersion> AvailableVersions { get; } = [];
    public ObservableCollection<RetroToolVersion> DownloadedVersions { get; } = [];

    public RetroViewModel(IRetroToolService retroToolService)
    {
        _retroToolService = retroToolService;
        _selectedTool = RetroTool.Dxvk; // Default
    }

    async partial void OnSelectedToolChanged(RetroTool value)
    {
        await LoadVersionsAsync();
    }

    public async Task InitializeAsync()
    {
        if (AvailableVersions.Count > 0) return;
        await LoadVersionsAsync();
    }

    [RelayCommand]
    private async Task Refresh()
    {
        await LoadVersionsAsync();
    }

    private async Task LoadVersionsAsync()
    {
        if (IsLoading) return;

        IsLoading = true;
        IsError = false;
        StatusMessage = "Fetching versions...";
        AvailableVersions.Clear();
        DownloadedVersions.Clear();

        try
        {
            var available = await _retroToolService.GetAvailableVersionsAsync(SelectedTool);
            foreach (var v in available)
            {
                AvailableVersions.Add(v);
            }

            var downloaded = await _retroToolService.GetDownloadedVersionsAsync(SelectedTool);
            foreach (var v in downloaded)
            {
                DownloadedVersions.Add(v);
            }
            
            StatusMessage = string.Empty;
        }
        catch (Exception ex)
        {
            IsError = true;
            StatusMessage = $"Failed to load versions: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task DownloadVersion(RetroToolVersion version)
    {
        if (IsDownloading) return;

        IsDownloading = true;
        DownloadProgressValue = 0;
        DownloadProgressText = "Starting download...";
        IsError = false;

        var progress = new Progress<DownloadProgress>(p =>
        {
            DownloadProgressValue = p.PercentComplete;
            DownloadProgressText = $"{p.BytesDownloadedFormatted} / {p.TotalBytesFormatted}";
        });

        try
        {
            await _retroToolService.DownloadVersionAsync(version, progress);
            
            // Refresh downloaded list
            var downloaded = await _retroToolService.GetDownloadedVersionsAsync(SelectedTool);
            DownloadedVersions.Clear();
            foreach (var v in downloaded)
            {
                DownloadedVersions.Add(v);
            }
            
            StatusMessage = "Download complete";
        }
        catch (Exception ex)
        {
            IsError = true;
            StatusMessage = $"Download failed: {ex.Message}";
        }
        finally
        {
            IsDownloading = false;
            DownloadProgressText = string.Empty;
            DownloadProgressValue = 0;
        }
    }

    [RelayCommand]
    private async Task DeleteVersion(RetroToolVersion version)
    {
        try
        {
            await _retroToolService.DeleteVersionAsync(SelectedTool, version.Version);
            DownloadedVersions.Remove(version);
        }
        catch (Exception ex)
        {
            IsError = true;
            StatusMessage = $"Delete failed: {ex.Message}";
        }
    }
}
