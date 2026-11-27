using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using AutoMute.Core;

namespace AutoMute.UI
{
    public static class IconFactory
    {
        public static Icon CreateTrayIcon(EngineStatus status)
        {
            using (Bitmap bmp = RenderSpeakerBitmap(status, 32))
            {
                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }

        public static Bitmap RenderSpeakerBitmap(EngineStatus status, int size)
        {
            Bitmap bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                float s = size / 32.0f;

                Color badgeColor;
                if (status == EngineStatus.AutoMuted || status == EngineStatus.AutoCapped)
                {
                    badgeColor = Color.FromArgb(220, 38, 38);
                }
                else if (status == EngineStatus.Paused)
                {
                    badgeColor = Color.FromArgb(217, 119, 6);
                }
                else
                {
                    badgeColor = Color.FromArgb(16, 185, 129);
                }

                using (SolidBrush bgBrush = new SolidBrush(badgeColor))
                {
                    g.FillEllipse(bgBrush, 1 * s, 1 * s, 30 * s, 30 * s);
                }

                PointF[] speaker = new PointF[]
                {
                    new PointF(7 * s, 13 * s),
                    new PointF(11.5f * s, 13 * s),
                    new PointF(17 * s, 8.5f * s),
                    new PointF(17 * s, 23.5f * s),
                    new PointF(11.5f * s, 19 * s),
                    new PointF(7 * s, 19 * s)
                };
                using (SolidBrush whiteBrush = new SolidBrush(Color.White))
                {
                    g.FillPolygon(whiteBrush, speaker);
                }

                if (status == EngineStatus.Monitoring)
                {
                    using (Pen wavePen = new Pen(Color.White, 2.2f * s))
                    {
                        wavePen.StartCap = LineCap.Round;
                        wavePen.EndCap = LineCap.Round;
                        g.DrawArc(wavePen, 16 * s, 11.5f * s, 6 * s, 9 * s, -55, 110);
                        g.DrawArc(wavePen, 18 * s, 8.5f * s, 8.5f * s, 15 * s, -55, 110);
                    }
                }
                else if (status == EngineStatus.AutoMuted || status == EngineStatus.AutoCapped)
                {
                    using (Pen xPen = new Pen(Color.White, 2.4f * s))
                    {
                        xPen.StartCap = LineCap.Round;
                        xPen.EndCap = LineCap.Round;
                        if (status == EngineStatus.AutoMuted)
                        {
                            g.DrawLine(xPen, 20 * s, 12 * s, 25.5f * s, 20 * s);
                            g.DrawLine(xPen, 25.5f * s, 12 * s, 20 * s, 20 * s);
                        }
                        else
                        {
                            g.DrawArc(xPen, 17 * s, 12 * s, 6 * s, 8 * s, -45, 90);
                            g.DrawLine(xPen, 24.5f * s, 10 * s, 24.5f * s, 22 * s);
                        }
                    }
                }
                else
                {
                    using (SolidBrush pauseBrush = new SolidBrush(Color.White))
                    {
                        g.FillRectangle(pauseBrush, 20 * s, 11.5f * s, 2.3f * s, 9 * s);
                        g.FillRectangle(pauseBrush, 23.8f * s, 11.5f * s, 2.3f * s, 9 * s);
                    }
                }
            }
            return bmp;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);
    }
}
