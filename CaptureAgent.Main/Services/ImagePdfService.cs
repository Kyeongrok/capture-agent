using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;

namespace CaptureAgent.Main.Services;

public interface IImagePdfService
{
    /// <summary>
    /// 폴더 안의 이미지(png/jpg/jpeg/bmp/gif)를 파일 이름 순으로 한 장씩 페이지로 넣은 PDF를 만든다.
    /// PDF는 그 폴더 안에 "폴더이름.pdf"로 저장하고(이미 있으면 _1, _2 ...), 저장한 경로를 돌려준다.
    /// 이미지가 없으면 null.
    /// </summary>
    string? CreatePdfFromDirectory(string directory);
}

/// <summary>
/// 외부 라이브러리 없이 PDF를 직접 쓴다. 각 이미지는 흰 배경 위에 그려 JPEG(DCTDecode)로 넣고,
/// 페이지 크기는 이미지 픽셀을 96 DPI로 본 크기(1px = 0.75pt)로 맞춘다.
/// </summary>
public class ImagePdfService : IImagePdfService
{
    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".bmp", ".gif"];
    private const long JpegQuality = 92L;

    public string? CreatePdfFromDirectory(string directory)
    {
        var files = Directory.EnumerateFiles(directory)
            .Where(f => ImageExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (files.Count == 0)
        {
            return null;
        }

        var outputPath = GetAvailablePath(directory);
        using var stream = new FileStream(outputPath, FileMode.CreateNew, FileAccess.Write);
        WritePdf(stream, files);
        return outputPath;
    }

    private static string GetAvailablePath(string directory)
    {
        var name = new DirectoryInfo(directory).Name;
        var path = Path.Combine(directory, $"{name}.pdf");
        for (int i = 1; File.Exists(path); i++)
        {
            path = Path.Combine(directory, $"{name}_{i}.pdf");
        }
        return path;
    }

    private static void WritePdf(Stream stream, List<string> files)
    {
        // 객체 번호: 1 = Catalog, 2 = Pages, 이후 이미지마다 [Page, Content, Image] 3개씩.
        var offsets = new List<long>();
        int pageCount = files.Count;

        void Write(string text)
        {
            var bytes = Encoding.ASCII.GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
        }

        void BeginObject(int number)
        {
            while (offsets.Count < number) offsets.Add(0);
            offsets[number - 1] = stream.Position;
            Write($"{number} 0 obj\n");
        }

        Write("%PDF-1.4\n");
        // 바이너리 데이터가 들어 있음을 알리는 주석 줄(0x80 이상 바이트 4개).
        stream.Write([(byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n']);

        BeginObject(1);
        Write("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");

        var kids = string.Join(" ", Enumerable.Range(0, pageCount).Select(i => $"{3 + i * 3} 0 R"));
        BeginObject(2);
        Write($"<< /Type /Pages /Kids [{kids}] /Count {pageCount} >>\nendobj\n");

        for (int i = 0; i < pageCount; i++)
        {
            int pageObj = 3 + i * 3;
            int contentObj = pageObj + 1;
            int imageObj = pageObj + 2;

            var (jpeg, widthPx, heightPx) = EncodeJpeg(files[i]);
            string w = (widthPx * 0.75).ToString("0.##", CultureInfo.InvariantCulture);
            string h = (heightPx * 0.75).ToString("0.##", CultureInfo.InvariantCulture);

            BeginObject(pageObj);
            Write($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {w} {h}] " +
                  $"/Resources << /XObject << /Im0 {imageObj} 0 R >> >> /Contents {contentObj} 0 R >>\nendobj\n");

            var content = $"q {w} 0 0 {h} 0 0 cm /Im0 Do Q";
            BeginObject(contentObj);
            Write($"<< /Length {content.Length} >>\nstream\n{content}\nendstream\nendobj\n");

            BeginObject(imageObj);
            Write($"<< /Type /XObject /Subtype /Image /Width {widthPx} /Height {heightPx} " +
                  $"/ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {jpeg.Length} >>\nstream\n");
            stream.Write(jpeg, 0, jpeg.Length);
            Write("\nendstream\nendobj\n");
        }

        long xrefPosition = stream.Position;
        Write($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            Write($"{offset:D10} 00000 n \n");
        }
        Write($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{xrefPosition}\n%%EOF\n");
    }

    /// <summary>이미지를 흰 배경의 24비트 RGB로 그린 뒤 JPEG 바이트로 만든다(투명 영역이 검게 나오지 않게).</summary>
    private static (byte[] Jpeg, int Width, int Height) EncodeJpeg(string file)
    {
        using var source = Image.FromFile(file);
        using var bitmap = new Bitmap(source.Width, source.Height, PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.White);
            g.DrawImage(source, 0, 0, source.Width, source.Height);
        }

        var codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
        using var parameters = new EncoderParameters(1);
        parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, JpegQuality);

        using var ms = new MemoryStream();
        bitmap.Save(ms, codec, parameters);
        return (ms.ToArray(), bitmap.Width, bitmap.Height);
    }
}
