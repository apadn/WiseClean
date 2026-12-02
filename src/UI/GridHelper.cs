using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WiseClean.UI
{
    internal static class GridHelper
    {
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        [DllImport("user32.dll")]
        private static extern bool EnumChildWindows(IntPtr hWnd, EnumProc lpEnumFunc, IntPtr lParam);

        private delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);

        private static void ApplyDarkTheme(IntPtr hwnd)
        {
            try { SetWindowTheme(hwnd, "DarkMode_Explorer", null); } catch { }
        }

        public static void DarkScrollbars(Control c)
        {
            try
            {
                ApplyDarkTheme(c.Handle);
                EnumChildWindows(c.Handle, delegate(IntPtr h, IntPtr l) { ApplyDarkTheme(h); return true; }, IntPtr.Zero);
            }
            catch { }
        }

        public static void DoubleBuffer(Control c)
        {
            try
            {
                PropertyInfo pi = typeof(Control).GetProperty("DoubleBuffered",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (pi != null) pi.SetValue(c, true, null);
            }
            catch { }
        }

        public static void Apply(DataGridView g)
        {
            g.EnableHeadersVisualStyles = false;
            g.BorderStyle = BorderStyle.None;
            g.BackgroundColor = Theme.Card;
            g.GridColor = Theme.LineSoft;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.ColumnHeadersHeight = Theme.Sx(38);
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersDefaultCellStyle.BackColor = Theme.Card;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Theme.TextFaint;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Card;
            g.ColumnHeadersDefaultCellStyle.SelectionForeColor = Theme.TextFaint;
            g.ColumnHeadersDefaultCellStyle.Font = Theme.FontSmall;
            g.ColumnHeadersDefaultCellStyle.Padding = new Padding(Theme.Sx(6), 0, 0, 0);
            g.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

            g.RowHeadersVisible = false;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.AllowUserToResizeColumns = false;
            g.AllowUserToOrderColumns = false;
            g.MultiSelect = true;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.RowTemplate.Height = Theme.Sx(36);
            g.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            g.ScrollBars = ScrollBars.Vertical;

            g.DefaultCellStyle.BackColor = Theme.Card;
            g.DefaultCellStyle.ForeColor = Theme.Text;
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(34, 43, 52);
            g.DefaultCellStyle.SelectionForeColor = Theme.Text;
            g.DefaultCellStyle.Font = Theme.FontBase;
            g.DefaultCellStyle.Padding = new Padding(Theme.Sx(6), 0, Theme.Sx(4), 0);
            g.DefaultCellStyle.WrapMode = DataGridViewTriState.False;

            g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(25, 29, 36);
            g.AlternatingRowsDefaultCellStyle.SelectionBackColor = Color.FromArgb(34, 43, 52);

            g.GridColor = Color.FromArgb(31, 35, 42);
            DoubleBuffer(g);

            g.HandleCreated += delegate
            {
                g.BeginInvoke(new Action(delegate { DarkScrollbars(g); }));
            };
        }

        public static DataGridViewTextBoxColumn TextCol(string header, string name, int width, bool fill)
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.HeaderText = header;
            c.Name = name;
            c.Width = width;
            c.ReadOnly = true;
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            if (fill) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            return c;
        }

        public static DataGridViewTextBoxColumn SizeCol(string header, int width)
        {
            DataGridViewTextBoxColumn c = TextCol(header, header, width, false);
            c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            return c;
        }

        public static DataGridViewCheckBoxColumn CheckCol(string header, int width)
        {
            DataGridViewCheckBoxColumn c = new DataGridViewCheckBoxColumn();
            c.HeaderText = header;
            c.Name = header;
            c.Width = width;
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            c.FalseValue = "0";
            c.TrueValue = "1";
            c.FlatStyle = FlatStyle.Standard;
            return c;
        }
    }
}
