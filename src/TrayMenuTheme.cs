using System.Drawing;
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
