using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
public static class TemporaryDatabaseIcon
{
    public static void Write(string path)
    {
        int[] sizes = { 16, 32, 48 }; byte[][] images = new byte[sizes.Length][];
        for (int index = 0; index < sizes.Length; index++)
        {
            int size = sizes[index];
            using (var bitmap = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (var graphics = Graphics.FromImage(bitmap))
            using (var body = new SolidBrush(Color.FromArgb(35, 104, 206)))
            using (var top = new SolidBrush(Color.FromArgb(75, 153, 239)))
            using (var edge = new Pen(Color.FromArgb(226, 240, 255), 2.5f))
            {
                graphics.Clear(Color.Transparent); graphics.SmoothingMode = SmoothingMode.AntiAlias; graphics.ScaleTransform(size / 64f, size / 64f);
                graphics.FillRectangle(body, 10, 15, 44, 35); graphics.FillEllipse(body, 10, 43, 44, 14);
                graphics.FillEllipse(top, 10, 8, 44, 14); graphics.DrawEllipse(edge, 10, 8, 44, 14);
                graphics.DrawLine(edge, 10, 15, 10, 50); graphics.DrawLine(edge, 54, 15, 54, 50);
                graphics.DrawArc(edge, 10, 22, 44, 14, 0, 180); graphics.DrawArc(edge, 10, 34, 44, 14, 0, 180); graphics.DrawArc(edge, 10, 43, 44, 14, 0, 180);
                using (var stream = new MemoryStream()) using (var writer = new BinaryWriter(stream))
                {
                    int maskStride = ((size + 31) / 32) * 4;
                    writer.Write(40); writer.Write(size); writer.Write(size * 2); writer.Write((short)1); writer.Write((short)32); writer.Write(0); writer.Write(size * size * 4 + maskStride * size); writer.Write(0); writer.Write(0); writer.Write(0); writer.Write(0);
                    for (int y = size - 1; y >= 0; y--) for (int x = 0; x < size; x++) { Color pixel = bitmap.GetPixel(x, y); writer.Write(pixel.B); writer.Write(pixel.G); writer.Write(pixel.R); writer.Write(pixel.A); }
                    for (int y = size - 1; y >= 0; y--) { var mask = new byte[maskStride]; for (int x = 0; x < size; x++) if (bitmap.GetPixel(x, y).A == 0) mask[x / 8] |= (byte)(128 >> (x % 8)); writer.Write(mask); }
                    images[index] = stream.ToArray();
                }
            }
        }
        using (var stream = File.Create(path)) using (var writer = new BinaryWriter(stream))
        {
            writer.Write((short)0); writer.Write((short)1); writer.Write((short)sizes.Length); int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++) { writer.Write((byte)sizes[i]); writer.Write((byte)sizes[i]); writer.Write((short)0); writer.Write((short)1); writer.Write((short)32); writer.Write(images[i].Length); writer.Write(offset); offset += images[i].Length; }
            foreach (var data in images) writer.Write(data);
        }
    }
}