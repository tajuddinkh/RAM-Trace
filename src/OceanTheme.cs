using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RamLight
{
    // UI-thread-owned palette and fonts; no monitoring callbacks or timers.
    internal static class OceanTheme
    {
        internal static readonly bool HighContrast = SystemInformation.HighContrast;
        internal static Color Tone(int rgb, Color fallback) { return HighContrast ? fallback : Color.FromArgb(unchecked((int)0xff000000) | rgb); }
        internal static readonly Color Background = Tone(0xF1F4F6, SystemColors.Control), Surface = Tone(0xFFFFFF, SystemColors.Window),
            Secondary = Tone(0xF6F8FA, SystemColors.Control), Seafoam = Tone(0xF6F8FA, SystemColors.Control),
            Ocean = Tone(0xE3E9ED, SystemColors.Control), Accent = Tone(0x215C69, SystemColors.Highlight),
            Hover = Tone(0x194D59, SystemColors.Highlight), Pressed = Tone(0x153F49, SystemColors.Highlight),
            Text = Tone(0x1E303D, SystemColors.WindowText), SecondaryText = Tone(0x526575, SystemColors.WindowText),
            MutedText = Tone(0x586B79, SystemColors.WindowText), Border = Tone(0xCCD6DD, SystemColors.WindowText),
            Divider = Tone(0xE0E6EA, SystemColors.WindowText), Alternate = Tone(0xF6F8FA, SystemColors.Window),
            Selection = Tone(0xD9E8EE, SystemColors.Highlight), SelectionText = Tone(0x1E303D, SystemColors.HighlightText),
            ActiveText = Tone(0xFFFFFF, SystemColors.HighlightText), Warning = Tone(0x825813, SystemColors.WindowText),
            Blue = Tone(0xF0F4F8, SystemColors.Window), Yellow = Tone(0xFAF6ED, SystemColors.Window),
            Orange = Tone(0xFAF2EC, SystemColors.Window), Red = Tone(0xFAEFEE, SystemColors.Window);
        internal const float Body = 10F, Small = 10F, Heading = 11F, CardValue = 20F, LiveValue = 20F, SummaryValue = 14F;
        internal const int Gap = 5, OuterPadding = 12, RowHeight = 29, HeaderHeight = 34, FooterHeight = 55;
        private static readonly Dictionary<string, Font> Fonts = new Dictionary<string, Font>();
        internal static Font Font(float size, FontStyle style)
        {
            string key = size.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ":" + (int)style;
            Font font;
            if (!Fonts.TryGetValue(key, out font))
            {
                font = new Font("Segoe UI", size, style, GraphicsUnit.Point);
                Fonts.Add(key, font);
            }
            return font;
        }
        internal static void ReleaseFonts() { foreach (Font font in Fonts.Values) font.Dispose(); Fonts.Clear(); }
        internal static int Px(int value, int dpi) { return Math.Max(1, (int)Math.Round(value * Math.Max(96, dpi) / 96.0)); }
        internal static int TextWidth(Graphics graphics,string text,Font font)
        { return TextRenderer.MeasureText(graphics,text,font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Width; }
        internal static int LineHeight(Graphics graphics,Font font,int lines)
        { return Math.Max((int)Math.Ceiling(font.GetHeight(graphics)),TextRenderer.MeasureText(graphics,"Ag",font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix).Height)*Math.Max(1,lines); }
        internal static bool FooterFits(int width,int hint,int author,int actions,int padding)
        { return width>=hint+author+actions+padding; }
        internal static int SplitDistance(int usable,int top,int bottom,int desiredBottom)
        { return Math.Max(top,Math.Min(usable-bottom,usable-desiredBottom)); }
        internal static int[] AllocateColumns(int width,int[] minimum,int[] maximum,int[] weights)
        {
            int[] result=(int[])minimum.Clone(); int remaining=width;
            foreach(int v in result) remaining-=v;
            while(remaining>0) {
                int total=0; for(int i=0;i<result.Length;i++) if(result[i]<maximum[i]) total+=weights[i];
                if(total<=0) break;
                int before=remaining;
                for(int i=0;i<result.Length && remaining>0;i++) {
                    if(weights[i]<=0 || result[i]>=maximum[i]) continue;
                    int add=Math.Min(remaining,Math.Min(maximum[i]-result[i],Math.Max(1,(int)((long)before*weights[i]/total))));
                    result[i]+=add; remaining-=add;
                }
                if(before==remaining) break;
            }
            return result;
        }
        internal static Color ThresholdText(int band) {
            if(HighContrast) return SystemColors.WindowText;
            switch(band) {case 1:return Color.FromArgb(62,90,119);case 2:return Color.FromArgb(130,88,19);case 3:return Color.FromArgb(151,68,25);case 4:return Color.FromArgb(163,62,56);default:return Text;}
        }
        internal static int[] FillColumns(int width,int[] minimum,int[] weights) {
            int[] maximum=new int[minimum.Length]; for(int i=0;i<maximum.Length;i++) maximum[i]=Math.Max(width,minimum[i]);
            return AllocateColumns(width,minimum,maximum,weights);
        }
        internal static Color Threshold(int band) { switch (band) { case 1: return Blue; case 2: return Yellow; case 3: return Orange; case 4: return Red; default: return Color.Empty; } }
        internal static double Contrast(Color a, Color b)
        {
            double x = Luminance(a), y = Luminance(b); return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);
        }
        private static double Channel(byte v) { double x=v/255.0; return x<=.04045 ? x/12.92 : Math.Pow((x+.055)/1.055,2.4); }
        private static double Luminance(Color c) { return .2126*Channel(c.R)+.7152*Channel(c.G)+.0722*Channel(c.B); }
        internal static void StyleCombo(ComboBox combo) {
            combo.BackColor=Surface; combo.ForeColor=Text;
            if(HighContrast) return;
            combo.FlatStyle=FlatStyle.Flat; combo.DrawMode=DrawMode.OwnerDrawFixed;
            combo.DrawItem+=delegate(object sender,DrawItemEventArgs e) {
                if(e.Index<0) return;
                bool selected=(e.State & DrawItemState.Selected)!=0;
                using(SolidBrush b=new SolidBrush(selected?Selection:Surface)) e.Graphics.FillRectangle(b,e.Bounds);
                TextRenderer.DrawText(e.Graphics,Convert.ToString(combo.Items[e.Index]),combo.Font,e.Bounds,selected?SelectionText:Text,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
                e.DrawFocusRectangle();
            };
        }
        internal static void StyleButton(Button b, bool active)
        {
            b.UseVisualStyleBackColor = HighContrast;
            b.FlatStyle = HighContrast ? FlatStyle.System : FlatStyle.Flat;
            b.BackColor = active ? Accent : Surface;
            b.ForeColor = active ? ActiveText : Text;
            b.FlatAppearance.BorderColor = active ? Accent : Border;
            b.FlatAppearance.MouseOverBackColor = active ? Hover : Ocean;
            b.FlatAppearance.MouseDownBackColor = active ? Pressed : Selection;
            b.FlatAppearance.BorderSize = 1;
            b.Padding = new Padding(8, 0, 8, 0);
            b.Font = Font(Small, FontStyle.Regular);
            b.AccessibleName = b.Text;
        }
        internal static void StyleGrid(DataGridView grid)
        {
            grid.BackgroundColor = Surface; grid.BorderStyle = BorderStyle.None;
            grid.GridColor = Divider; grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            grid.EnableHeadersVisualStyles = HighContrast;
            grid.Font = Font(Body, FontStyle.Regular);
            grid.ColumnHeadersDefaultCellStyle.Font = Font(Small, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.BackColor = Ocean;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Text;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Ocean;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Text;
            grid.DefaultCellStyle.BackColor = Surface;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Alternate;
            grid.DefaultCellStyle.ForeColor = Text;
            grid.DefaultCellStyle.SelectionBackColor = Selection;
            grid.DefaultCellStyle.SelectionForeColor = SelectionText;
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
            grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            grid.ShowCellToolTips = true;
        }
        internal static void StyleMenu(ContextMenuStrip menu)
        {
            menu.Font = Font(Body, FontStyle.Regular);
            if (HighContrast) return;
            menu.Renderer = new ToolStripProfessionalRenderer(new OceanMenuColours()) { RoundedEdges = false };
            menu.BackColor = Surface; menu.ForeColor = Text;
            foreach (ToolStripItem item in menu.Items) item.ForeColor = Text;
        }
        private sealed class OceanMenuColours : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Surface; } }
            public override Color ImageMarginGradientBegin { get { return Secondary; } }
            public override Color ImageMarginGradientMiddle { get { return Secondary; } }
            public override Color ImageMarginGradientEnd { get { return Secondary; } }
            public override Color MenuBorder { get { return Border; } }
            public override Color MenuItemBorder { get { return Accent; } }
            public override Color MenuItemSelected { get { return Selection; } }
            public override Color MenuItemSelectedGradientBegin { get { return Selection; } }
            public override Color MenuItemSelectedGradientEnd { get { return Selection; } }
            public override Color SeparatorDark { get { return Divider; } }
            public override Color SeparatorLight { get { return Surface; } }
            public override Color CheckBackground { get { return Seafoam; } }
        }
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
        internal static void TryChrome(Form form)
        {
            if (HighContrast || !form.IsHandleCreated || Environment.OSVersion.Version.Build < 22000) return;
            try { SetChrome(form,34,Border); SetChrome(form,35,Secondary); SetChrome(form,36,Text); }
            catch (DllNotFoundException) {} catch (EntryPointNotFoundException) {}
        }
        private static void SetChrome(Form f,int attr,Color colour) { int value=ColorTranslator.ToWin32(colour); DwmSetWindowAttribute(f.Handle,attr,ref value,4); }
        // All existing application messages are OK-only. Keep native modality and keyboard semantics.
        internal static DialogResult ShowMessage(IWin32Window owner, string message, string title, MessageBoxIcon severity)
        {
            if (HighContrast) return MessageBox.Show(owner,message,title,MessageBoxButtons.OK,severity);
            using (Form dialog=new Form())
            {
                dialog.Text=title; dialog.StartPosition=owner==null?FormStartPosition.CenterScreen:FormStartPosition.CenterParent;
                dialog.FormBorderStyle=FormBorderStyle.FixedDialog; dialog.MinimizeBox=false; dialog.MaximizeBox=false; dialog.ShowInTaskbar=false;
                dialog.AutoScaleMode=AutoScaleMode.Dpi; dialog.AutoScaleDimensions=new SizeF(96,96); dialog.ClientSize=new Size(460,220);
                dialog.Font=Font(Body,FontStyle.Regular); dialog.BackColor=Background; dialog.ForeColor=Text;
                var host=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=1, RowCount=3, Padding=new Padding(14) };
                host.RowStyles.Add(new RowStyle(SizeType.Absolute,30)); host.RowStyles.Add(new RowStyle(SizeType.Percent,100)); host.RowStyles.Add(new RowStyle(SizeType.Absolute,38));
                var heading=new Label { Dock=DockStyle.Fill, Text=severity==MessageBoxIcon.Error?"Error":severity==MessageBoxIcon.Warning?"Warning":"Information", Font=Font(Heading,FontStyle.Bold), ForeColor=severity==MessageBoxIcon.Information?Accent:Warning, TextAlign=ContentAlignment.MiddleLeft };
                var body=new TextBox { Dock=DockStyle.Fill, Multiline=true, ReadOnly=true, BorderStyle=BorderStyle.None, BackColor=Surface, ForeColor=Text, ScrollBars=ScrollBars.Vertical, Text=message, AccessibleName="Message" };
                var ok=new Button { Text="OK", DialogResult=DialogResult.OK, Anchor=AnchorStyles.Right, Width=94, Height=30 };
                StyleButton(ok,true); host.Controls.Add(heading,0,0); host.Controls.Add(body,0,1); host.Controls.Add(ok,0,2); dialog.Controls.Add(host);
                dialog.AcceptButton=ok; dialog.CancelButton=ok; dialog.Shown+=delegate { TryChrome(dialog); ok.Focus(); };
                return owner==null?dialog.ShowDialog():dialog.ShowDialog(owner);
            }
        }
    }
    internal sealed class OceanPanel : Panel
    {
        internal bool AccentTop { get; set; }
        internal OceanPanel() { DoubleBuffered=true; BackColor=OceanTheme.Surface; Padding=new Padding(1); }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); if (Width<2 || Height<2) return;
            using (Pen p=new Pen(OceanTheme.Border)) e.Graphics.DrawRectangle(p,0,0,Width-1,Height-1);
            if(AccentTop) using(SolidBrush brush=new SolidBrush(OceanTheme.Accent)) e.Graphics.FillRectangle(brush,1,1,Math.Max(0,Width-2),OceanTheme.Px(3,DeviceDpi));
        }
    }
    internal sealed class OceanLegend : Label
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            if (OceanTheme.HighContrast) { base.OnPaint(e); return; }
            int x=Padding.Left, swatch=OceanTheme.Px(12,DeviceDpi), gap=OceanTheme.Px(5,DeviceDpi);
            string[] labels={"[1] 250+ MiB","[2] 500+ MiB","[3] 1+ GiB","[4] 2+ GiB"};
            TextFormatFlags flags=TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
            int total=0; foreach(string label in labels) total+=swatch+gap+TextRenderer.MeasureText(e.Graphics,label,Font,Size.Empty,flags).Width+gap*3;
            if(total>Width-Padding.Horizontal) { base.OnPaint(e); return; }
            for(int i=0;i<labels.Length;i++) {
                Rectangle box=new Rectangle(x,(Height-swatch)/2,swatch,swatch);
                using(SolidBrush brush=new SolidBrush(OceanTheme.ThresholdText(i+1))) e.Graphics.FillRectangle(brush,box);
                using(Pen pen=new Pen(OceanTheme.Border)) e.Graphics.DrawRectangle(pen,box);
                x+=swatch+gap; int width=TextRenderer.MeasureText(e.Graphics,labels[i],Font,Size.Empty,flags).Width+gap;
                TextRenderer.DrawText(e.Graphics,labels[i],Font,new Rectangle(x,0,width,Height),OceanTheme.Text,flags); x+=width+gap*2;
            }
        }
    }
    internal sealed class OceanTabs : TabControl
    {
        private int hover=-1;
        internal OceanTabs() { DrawMode=TabDrawMode.OwnerDrawFixed; HotTrack=true; SizeMode=TabSizeMode.Fixed; Appearance=TabAppearance.Normal; }
        internal void MeasureTabs(Graphics graphics,int dpi)
        {
            int width=0; Font bold=OceanTheme.Font(OceanTheme.Body,FontStyle.Bold);
            foreach(TabPage page in TabPages) width=Math.Max(width,OceanTheme.TextWidth(graphics,page.Text,bold));
            Size target=new Size(width+OceanTheme.Px(36,dpi),OceanTheme.LineHeight(graphics,bold,1)+OceanTheme.Px(12,dpi));
            if(ItemSize!=target) ItemSize=target;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); int next=-1;
            for(int i=0;i<TabCount;i++) if(GetTabRect(i).Contains(e.Location)) {next=i;break;}
            if(next!=hover){int old=hover;hover=next;if(old>=0&&old<TabCount)Invalidate(GetTabRect(old));if(next>=0)Invalidate(GetTabRect(next));}
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); int old=hover;hover=-1;if(old>=0&&old<TabCount)Invalidate(GetTabRect(old)); }
        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if(e.Index<0 || e.Index>=TabCount)return;
            Rectangle r=GetTabRect(e.Index); bool selected=e.Index==SelectedIndex;
            Color bg=selected?OceanTheme.Surface:e.Index==hover?OceanTheme.Selection:OceanTheme.Secondary;
            Color fg=selected?OceanTheme.SelectionText:OceanTheme.Text;
            using(SolidBrush brush=new SolidBrush(bg)) e.Graphics.FillRectangle(brush,r);
            if(!selected && !OceanTheme.HighContrast) using(Pen divider=new Pen(OceanTheme.Divider)) e.Graphics.DrawLine(divider,r.Right-1,r.Top+3,r.Right-1,r.Bottom-4);
            int inset=OceanTheme.Px(7,DeviceDpi);
            TextRenderer.DrawText(e.Graphics,TabPages[e.Index].Text,OceanTheme.Font(OceanTheme.Body,selected?FontStyle.Bold:FontStyle.Regular),Rectangle.Inflate(r,-inset,-2),fg,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            if(selected) using(SolidBrush brush=new SolidBrush(OceanTheme.Accent)) e.Graphics.FillRectangle(brush,r.Left,r.Bottom-OceanTheme.Px(3,DeviceDpi),r.Width,OceanTheme.Px(3,DeviceDpi));
            if(selected&&Focused&&ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(r,-3,-4),fg,bg);
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }
}
