using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using Path=System.Windows.Shapes.Path;

namespace HamirDock;

// Monochrome vector glyphs supplied for Silo (select-all, groups, plus).
internal static class IconShapes
{
    private const string SelectAllData="M3.78,66.082h47.875c2.045,0,3.717,1.988,3.717,4.414v46.479c0,2.43-1.671,4.416-3.717,4.416H3.78c-2.043,0-3.717-1.986-3.717-4.416V70.496C0.063,68.07,1.737,66.082,3.78,66.082L3.78,66.082z M71.224,0H119.1c2.046,0,3.717,1.986,3.717,4.415v46.479c0,2.429-1.671,4.413-3.717,4.413H71.224c-2.045,0-3.714-1.984-3.714-4.413V4.415C67.51,1.986,69.179,0,71.224,0L71.224,0z M3.714,0h47.878c2.045,0,3.717,1.986,3.717,4.415v46.479c0,2.429-1.671,4.413-3.717,4.413H3.714C1.671,55.307,0,53.323,0,50.894V4.415C0,1.986,1.671,0,3.714,0L3.714,0z M71.287,67.26h47.876c2.043,0,3.717,1.986,3.717,4.416v46.479c0,2.426-1.674,4.412-3.717,4.412H71.287c-2.045,0-3.717-1.986-3.717-4.412V71.676C67.57,69.246,69.242,67.26,71.287,67.26L71.287,67.26z";
    private const string GroupsData="M0 0h41.58v41.58H0V0zm297.31 186.76h83.68V362.3H186.96v-89.93h-83.68V96.83h194.03v89.93zm-82.62 85.61v62.2h138.57V214.49h-55.95v57.88h-82.62zm-83.68-147.81h138.58v120.08H131.01V124.56zm339.41 293.03H512v41.57h-41.58v-41.57zm0-208.8H512v41.58h-41.58v-41.58zm0-208.79H512v41.58h-41.58V0zM235.21 417.59h41.58v41.57h-41.58v-41.57zm0-417.59h41.58v41.58h-41.58V0zM0 417.59h41.58v41.57H0v-41.57zm0-208.8h41.58v41.58H0v-41.58z";
    private const string FolderData="M2.48,20.74h4.5v-9.86c0-1.37,1.11-2.48,2.48-2.48h4.41V2.48c0-1.37,1.11-2.48,2.48-2.48h40.26c1.37,0,2.48,1.11,2.48,2.48V8.4h54.3c1.37,0,2.48,1.11,2.48,2.48v9.86h4.53c1.37,0,2.48,1.11,2.48,2.48c0,0.18-0.02,0.36-0.06,0.52l-8.68,63.81c-0.28,2.08-1.19,4.01-2.59,5.41c-1.38,1.38-3.21,2.24-5.36,2.24H14.7c-2.16,0-4.03-0.87-5.43-2.26c-1.41-1.41-2.31-3.35-2.54-5.46l-6.72-64c-0.14-1.36,0.85-2.58,2.21-2.72C2.31,20.75,2.39,20.75,2.48,20.74L2.48,20.74L2.48,20.74z M9.46,25.71H5.23l6.43,61.27c0.1,0.98,0.5,1.85,1.1,2.46c0.5,0.5,1.17,0.81,1.93,0.81h91.5c0.75,0,1.38-0.3,1.87-0.79c0.62-0.62,1.03-1.53,1.17-2.55l8.32-61.19H9.46L9.46,25.71z M11.94,13.37v7.36l98.97-1.05v-6.31h-54.3c-1.37,0-2.48-1.11-2.48-2.48V4.97h-35.3v5.92c0,1.37-1.11,2.48-2.48,2.48H11.94L11.94,13.37z";
    private const string PlusData="M108.993,47.079c7.683-0.059,13.898,6.12,13.882,13.805c-0.018,7.683-6.26,13.959-13.942,14.019L75.24,75.138l-0.235,33.73c-0.063,7.619-6.338,13.789-14.014,13.78c-7.678-0.01-13.848-6.197-13.785-13.818l0.233-33.497l-33.558,0.235C6.2,75.628-0.016,69.448,0,61.764c0.018-7.683,6.261-13.959,13.943-14.018l33.692-0.236l0.236-33.73C47.935,6.161,54.209-0.009,61.885,0c7.678,0.009,13.848,6.197,13.784,13.818l-0.233,33.497L108.993,47.079L108.993,47.079z";
    internal static Path SelectAll(double size,Brush fill)=>Make(SelectAllData,size,fill);
    internal static Path Groups(double size,Brush fill)=>Make(GroupsData,size,fill);
    internal static Path Plus(double size,Brush fill)=>Make(PlusData,size,fill);
    internal static Path Folder(double size,Brush fill)=>Make(FolderData,size,fill);
    private static Path Make(string data,double size,Brush fill)
    {
        var path=new Path{Data=Geometry.Parse(data),Fill=fill,Stretch=Stretch.Uniform,Width=size,Height=size,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
        return path;
    }
}
