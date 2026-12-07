using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CaptureAgent.Forms.UI.Views;

namespace CaptureAgent.Forms.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    [ObservableProperty]
    private RegionViewModel? regionViewModel;

    /// <summary>하단 상태줄 문구.</summary>
    [ObservableProperty]
    private string statusMessage = DefaultStatusMessage;

    private const string DefaultStatusMessage = "사각형 영역을 지정하세요.";

    public MainWindowViewModel(RegionViewModel regionViewModel)
    {
        RegionViewModel = regionViewModel;
    }

    [RelayCommand]
    private void SelectNewRegion()
    {
        // 현재 메인 윈도우 최소화
        if (Application.Current.MainWindow is Window mainWindow)
        {
            mainWindow.WindowState = WindowState.Minimized;
        }

        // 오버레이 윈도우 생성 및 표시
        var overlayWindow = new ScreenOverlayWindow();
        overlayWindow.Show();
    }

    /// <summary>캡처 저장 폴더를 탐색기로 연다.</summary>
    [RelayCommand]
    private void OpenSaveFolder()
    {
        try
        {
            CaptureFolder.OpenSaveDirectory();
        }
        catch (System.Exception ex)
        {
            StatusMessage = $"폴더 열기 오류: {ex.Message}";
        }
    }

    /// <summary>폴더를 골라 그 폴더의 이미지를 PDF 한 파일로 만든다. 만드는 동안 버튼은 비활성화된다.</summary>
    [RelayCommand]
    private async Task MakePdfAsync()
    {
        var result = await CaptureFolder.PickFolderAndMakePdfAsync(Application.Current.MainWindow);
        if (result is { } r)
        {
            StatusMessage = r.Message;
        }
    }

    [RelayCommand]
    private void ShowMessage()
    {
        MessageBox.Show("Hello!", "CaptureAgent");
    }
}
