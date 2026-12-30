using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace SpeakerSwitch
{
    static class ArtworkBuilder
    {
        static void Main(string[] args)
        {
            int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
            using (var file = new BinaryWriter(File.Create("SpeakerSwitch.ico")))
            {
                file.Write((ushort)0);
                file.Write((ushort)1);
                file.Write((ushort)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                var images = new byte[sizes.Length][];
                for (int i = 0; i < sizes.Length; ++i)
                {
                    int size = sizes[i];
                    using (var icon = Artwork.AppIcon(size))
                    using (var mem = new MemoryStream())
                    {
                        icon.Save(mem, ImageFormat.Png);
                        images[i] = mem.ToArray();
                    }
                    file.Write((byte)size);
                    file.Write((byte)size);
                    file.Write((ushort)0);
                    file.Write((ushort)1);
                    file.Write((ushort)32);
                    file.Write(images[i].Length);
                    file.Write(offset);
                    offset += images[i].Length;
                }
                foreach (var image in images) file.Write(image);
            }
            if (args.Length == 0) return;
            Directory.CreateDirectory(args[0]);
            Render(args[0], "en");
            Render(args[0], "ru");
        }

        static void Render(string directory, string language)
        {
            Ui.Use(language);
            int width = Artwork.Width * 2, height = Artwork.Height * 2;
            using (var bmp = new Bitmap(2 * width + 32, height))
            using (var g = Graphics.FromImage(bmp))
            {
                for (int i = 0; i < 2; i++)
                {
                    var state = new Report { Output = new Output { Name = "HDMI" },
                        Format = new Wave { Channels = (ushort)(i == 0 ? 2 : 6), Mask = i == 0 ? Wave.Stereo : Wave.Side,
                        Rate = 48000u, ValidBits = 24 }};
                    using (var tile = new Bitmap(width, height))
                    using (var canvas = Graphics.FromImage(tile))
                    using (var shape = new System.Drawing.Drawing2D.GraphicsPath())
                    {
                        Artwork.Paint(canvas, 2, state, false);
                        shape.AddArc(0, 0, 64, 64, 180, 90);
                        shape.AddArc(width - 64, 0, 64, 64, 270, 90);
                        shape.AddArc(width - 64, height - 64, 64, 64, 0, 90);
                        shape.AddArc(0, height - 64, 64, 64, 90, 90);
                        shape.CloseFigure();
                        var save = g.Save();
                        g.TranslateTransform(i * (width + 32), 0);
                        g.SetClip(shape);
                        g.DrawImageUnscaled(tile, 0, 0);
                        g.Restore(save);
                    }
                }
                bmp.Save(Path.Combine(directory, "modes-" + language + ".png"), ImageFormat.Png);
            }
        }
    }
}
