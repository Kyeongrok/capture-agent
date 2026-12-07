using System.IO;
using System.Windows;
using CaptureAgent.Main.Services;

namespace CaptureAgent.Forms;

/// <summary>
/// 캡처 저장 폴더와, 그 폴더를 여는 일·폴더 이미지를 PDF로 만드는 일을 메인 창과 영역 툴바가 함께 쓴다.
/// </summary>
public static class CaptureFolder
{
    /// <summary>
    /// 이번 실행에서 캡처 파일을 저장할 폴더 경로. 바탕화면 아래 실행 시각 이름(yyyyMMdd_HHmmss)의 폴더다.
    /// 앱을 실행할 때마다 새 폴더를 쓰고, 처음 쓸 때 경로를 정한다.
    /// </summary>
    private static readonly Lazy<string> SaveDirectoryPath = new(() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
        DateTime.Now.ToString("yyyyMMdd_HHmmss")));

    /// <summary>캡처 저장 폴더. 없으면 만든다.</summary>
    public static string SaveDirectory
    {
        get
        {
            var path = SaveDirectoryPath.Value;
            Directory.CreateDirectory(path);
            return path;
        }
    }

    /// <summary>캡처 저장 폴더를 탐색기로 연다.</summary>
    public static void OpenSaveDirectory()
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"\"{SaveDirectory}\"",
            UseShellExecute = true
        });
    }

    /// <summary>
    /// 폴더 선택 창을 띄워(처음 위치는 저장 폴더) 고른 폴더의 이미지를 PDF 한 파일로 만든다.
    /// 취소하면 null, 그 밖에는 화면에 보일 결과 메시지와 오류 여부를 돌려준다.
    /// </summary>
    public static async Task<(string Message, bool IsError)?> PickFolderAndMakePdfAsync(Window? owner)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "PDF로 만들 이미지 폴더 선택",
            InitialDirectory = SaveDirectory
        };

        bool? picked = owner != null ? dialog.ShowDialog(owner) : dialog.ShowDialog();
        if (picked != true) return null;

        var directory = dialog.FolderName;
        try
        {
            var pdfService = AppServices.GetRequired<IImagePdfService>();
            var pdfPath = await Task.Run(() => pdfService.CreatePdfFromDirectory(directory));
            return pdfPath == null
                ? ("폴더에 이미지가 없습니다", true)
                : ($"PDF 저장됨: {pdfPath}", false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"PDF 오류: {ex}");
            return ($"PDF 오류: {ex.Message}", true);
        }
    }
}
