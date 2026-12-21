using System.Drawing;
using System.Windows.Forms;

namespace AutoMotion.Utilities
{
    /// <summary>
    /// Tepsi sağ tık menüsünü uygulamanın koyu lacivert paneline benzetir: koyu zemin, açık
    /// gri yazı, üzerine gelinen satırda koyu mavi vurgu ve sarı kenar, seçili satırda sarı işaret.
    /// WinForms menüsü WPF stillerini kullanamadığından renkler burada elle verilir.
    /// </summary>
    internal sealed class TrayMenuRenderer : ToolStripProfessionalRenderer
    {
        public static readonly Color Background = Color.FromArgb(0x15, 0x20, 0x2B);
        public static readonly Color Hover = Color.FromArgb(0x22, 0x32, 0x4A);
        public static readonly Color Accent = Color.FromArgb(0xFB, 0xCA, 0x1F);
        public static readonly Color Text = Color.FromArgb(0xC9, 0xD6, 0xE8);
        public static readonly Color Muted = Color.FromArgb(0x7F, 0x8E, 0xA3);
        public static readonly Color Line = Color.FromArgb(0x2E, 0x3D, 0x52);

        public TrayMenuRenderer() : base(new Palette()) { RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = !e.Item.Enabled ? (e.Item.Tag as string == "header" ? Accent : Muted) : Text;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Text;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            // Onay kutusu yerine sarı bir nokta: radyo seçimi ve aç/kapa satırları için aynı işaret.
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var r = e.ImageRectangle;
            int d = System.Math.Min(r.Width, r.Height) / 2;
            using var brush = new SolidBrush(Accent);
            g.FillEllipse(brush, r.X + (r.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using var pen = new Pen(Line);
            e.Graphics.DrawLine(pen, 28, y, e.Item.Width - 8, y);
        }

        private sealed class Palette : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Background;
            public override Color ImageMarginGradientBegin => Background;
            public override Color ImageMarginGradientMiddle => Background;
            public override Color ImageMarginGradientEnd => Background;
            public override Color MenuBorder => Line;
            public override Color MenuItemBorder => Accent;
            public override Color MenuItemSelected => Hover;
            public override Color MenuItemSelectedGradientBegin => Hover;
            public override Color MenuItemSelectedGradientEnd => Hover;
            public override Color MenuItemPressedGradientBegin => Hover;
            public override Color MenuItemPressedGradientEnd => Hover;
            public override Color CheckBackground => Background;
            public override Color CheckSelectedBackground => Hover;
            public override Color CheckPressedBackground => Hover;
            public override Color SeparatorDark => Line;
            public override Color SeparatorLight => Line;
        }
    }
}
