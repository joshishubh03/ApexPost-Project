using ZXing;
using ZXing.Common;

namespace ApexPost.Branch.Services;

/// <summary>
/// Draws the label's QR code and Code 128 barcode (UC4) with ZXing.Net, which comes with ZXing.Net.Maui (decision
/// D1). The bit matrix is written as a BMP image, so the same code works on Android and Windows and the label can be
/// shown on the laptop and scanned with the phone.
/// </summary>
public sealed class BarcodeImageService
{
    public ImageSource QrCode(string text, int size = 600) =>
        Render(text, BarcodeFormat.QR_CODE, size, size, margin: 2);

    public ImageSource Code128(string text, int width = 900, int height = 220) =>
        Render(text, BarcodeFormat.CODE_128, width, height, margin: 10);

    private static ImageSource Render(string text, BarcodeFormat format, int width, int height, int margin)
    {
        var hints = new Dictionary<EncodeHintType, object>
        {
            [EncodeHintType.MARGIN] = margin,
            [EncodeHintType.CHARACTER_SET] = "UTF-8"
        };
        BitMatrix matrix = new MultiFormatWriter().encode(text, format, width, height, hints);
        var bmp = ToBmp(matrix);
        return ImageSource.FromStream(() => new MemoryStream(bmp));
    }

    /// <summary>24-bit BMP, bottom-up rows padded to 4 bytes: black where the matrix is set, white elsewhere.</summary>
    private static byte[] ToBmp(BitMatrix matrix)
    {
        int width = matrix.Width, height = matrix.Height;
        var rowSize = (width * 3 + 3) & ~3;
        var pixelBytes = rowSize * height;
        var file = new byte[54 + pixelBytes];

        void WriteInt(int offset, int value) => BitConverter.GetBytes(value).CopyTo(file, offset);
        void WriteShort(int offset, short value) => BitConverter.GetBytes(value).CopyTo(file, offset);

        file[0] = (byte)'B';
        file[1] = (byte)'M';
        WriteInt(2, file.Length);
        WriteInt(10, 54);          // pixel data offset
        WriteInt(14, 40);          // BITMAPINFOHEADER size
        WriteInt(18, width);
        WriteInt(22, height);      // positive: bottom-up
        WriteShort(26, 1);         // planes
        WriteShort(28, 24);        // bits per pixel
        WriteInt(34, pixelBytes);
        WriteInt(38, 2835);        // 72 dpi
        WriteInt(42, 2835);

        for (var y = 0; y < height; y++)
        {
            var row = 54 + (height - 1 - y) * rowSize;
            for (var x = 0; x < width; x++)
            {
                var value = matrix[x, y] ? (byte)0 : (byte)255;
                var index = row + x * 3;
                file[index] = value;
                file[index + 1] = value;
                file[index + 2] = value;
            }
        }

        return file;
    }
}
