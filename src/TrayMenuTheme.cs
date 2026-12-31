using System.Drawing;
using System.Drawing.Drawing2D;
using Forms=System.Windows.Forms;

namespace HamirDock;

// The tray context menu is a WinForms control, so it needs its own explicit
// palette to follow the dock theme (it ignores the WPF resources).
internal sealed class TrayMenuColors:Forms.ProfessionalColorTable
{
    private readonly Color _back,_text,_accent,_hover;

    internal TrayMenuColors(Color back,Color text,Color accent,Color hover)
    {
        _back=back;_text=text;_accent=accent;_hover=hover;
    }

    public override Color ToolStripDropDownBackground=>_back;
    public override Color MenuBorder=>Color.FromArgb(90,_accent.R,_accent.G,_accent.B);
    public override Color MenuItemBorder=>_hover;
    public override Color MenuItemSelected=>_hover;
    public override Color MenuItemSelectedGradientBegin=>_hover;
    public override Color MenuItemSelectedGradientEnd=>_hover;
    public override Color MenuItemPressedGradientBegin=>_hover;
    public override Color MenuItemPressedGradientEnd=>_hover;
    public override Color ImageMarginGradientBegin=>_back;
    public override Color ImageMarginGradientMiddle=>_back;
    public override Color ImageMarginGradientEnd=>_back;
    public override Color SeparatorDark=>Color.FromArgb(70,_accent.R,_accent.G,_accent.B);
    public override Color SeparatorLight=>_back;
}

// Paints the hovered row itself so the highlight follows the dock accent
// instead of the system's blue selection.
internal sealed class TrayMenuRenderer:Forms.ToolStripProfessionalRenderer
{
    private readonly Color _back,_hover;

    internal TrayMenuRenderer(Color back,Color text,Color accent,Color hover):base(new TrayMenuColors(back,text,accent,hover))
    {
        _back=back;_hover=hover;
    }

    protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
    {
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        if(!e.Item.Selected||!e.Item.Enabled)
        {
            using var back=new SolidBrush(_back);
            g.FillRectangle(back,new Rectangle(Point.Empty,e.Item.Size));
            return;
        }
        var rect=new Rectangle(3,1,Math.Max(1,e.Item.Width-6),Math.Max(1,e.Item.Height-2));
        using var path=Round(rect,7);
        using var brush=new SolidBrush(_hover);
        g.FillPath(brush,path);
    }

    private static GraphicsPath Round(Rectangle r,int radius)
    {
        int d=radius*2;
        var path=new GraphicsPath();
        path.AddArc(r.X,r.Y,d,d,180,90);
        path.AddArc(r.Right-d,r.Y,d,d,270,90);
        path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
        path.AddArc(r.X,r.Bottom-d,d,d,90,90);
        path.CloseFigure();
        return path;
    }
}
