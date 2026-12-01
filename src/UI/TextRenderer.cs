using System.Drawing;
using System.Windows.Forms;

namespace WiseClean.UI
{
    /// <summary>
    /// 文本绘制兼容层：统一支持 (bounds, color, flags) 与 (color, bounds, flags) 两种参数顺序，
    /// 避免调用点写错参数位置。内部仍委托给 System.Windows.Forms.TextRenderer。
    /// </summary>
    internal static class TextRenderer
    {
        public static void DrawText(System.Drawing.IDeviceContext dc, string text, Font font,
            Rectangle bounds, Color color, TextFormatFlags flags)
        {
            System.Windows.Forms.TextRenderer.DrawText(dc, text, font, bounds, color, flags);
        }

        public static void DrawText(System.Drawing.IDeviceContext dc, string text, Font font,
            Color color, Rectangle bounds, TextFormatFlags flags)
        {
            System.Windows.Forms.TextRenderer.DrawText(dc, text, font, bounds, color, flags);
        }

        public static void DrawText(System.Drawing.IDeviceContext dc, string text, Font font,
            Rectangle bounds, Color color)
        {
            System.Windows.Forms.TextRenderer.DrawText(dc, text, font, bounds, color);
        }

        public static Size MeasureText(string text, Font font)
        {
            return System.Windows.Forms.TextRenderer.MeasureText(text, font);
        }

        public static Size MeasureText(string text, Font font, Size proposedSize, TextFormatFlags flags)
        {
            return System.Windows.Forms.TextRenderer.MeasureText(text, font, proposedSize, flags);
        }
    }
}
