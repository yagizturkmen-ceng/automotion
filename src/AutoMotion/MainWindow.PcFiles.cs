using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AutoMotion.Models;
using AutoMotion.Services;
using AutoMotion.Views;

namespace AutoMotion;

/// <summary>
/// Bilgisayar merkezi > Dosyalar: masaüstündeki bir öğeyi taşıma, kopyalama ya da Geri Dönüşüm
/// Kutusu'na atma. Her iş önce sorulur. Araç simgeye gidip öğeyi kargo olarak yükler, hedefe
/// (Geri Dönüşüm Kutusu simgesine ya da sol alttaki klasör noktasına) taşır ve orada işi yapar.
/// </summary>
public partial class MainWindow
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;
        public string pTo;
        public ushort fFlags;
        public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public string lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT op);

    private const uint FoDelete = 0x0003;
    private const ushort FofNoConfirmation = 0x0010, FofAllowUndo = 0x0040, FofWantNukeWarning = 0x4000;

    private sealed record DesktopItem(string Name, string Path, Rect Bounds);

    private ListBox filesList;

    private static IEnumerable<string> DesktopRoots() => new[]
    {
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
    }.Where(r => !string.IsNullOrEmpty(r));

    private static IEnumerable<string> ForbiddenRoots() => new[]
    {
        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
    };

    /// <summary>Masaüstündeki gerçek dosya/klasörler (simge konumlarıyla).</summary>
    private List<DesktopItem> DesktopFileItems()
    {
        var roots = DesktopRoots().ToList();
        return DesktopIconsWithPaths()
            .Where(i => !string.IsNullOrWhiteSpace(i.Name) && PcFileRules.IsAllowedSource(i.Path, roots)
                        && (File.Exists(i.Path) || Directory.Exists(i.Path)))
            .Select(i => new DesktopItem(i.Name, i.Path, i.Bounds))
            .OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>İşi başlatır: hedef klasörü seçtirir (taşı/kopyala), sorar, sonra aracı yollar.</summary>
    private void RequestFileOp(Vehicle vehicle, DesktopItem item, PcFileOp op)
    {
        if (item == null || !PcFileRules.IsAllowedSource(item.Path, DesktopRoots())) return;

        string destination = null;
        if (op != PcFileOp.Recycle)
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog { Title = Loc.T(op == PcFileOp.Move ? "files.move_to" : "files.copy_to") };
            if (dialog.ShowDialog() != true) return;
            destination = dialog.FolderName;
            if (!PcFileRules.IsAllowedDestination(destination, ForbiddenRoots()))
            {
                ShowToast(Loc.T("msg.file_bad_destination"));
                return;
            }
            if (op == PcFileOp.Copy && Directory.Exists(item.Path))
            {
                ShowToast(Loc.T("msg.file_no_folder_copy"));
                return;
            }
        }
        else if (!PcFileRules.CanRecycle(item.Path, IsFixedDrive(item.Path)))
        {
            ShowToast(Loc.T("msg.file_no_recycle"));
            return;
        }

        string question = op switch
        {
            PcFileOp.Move => Loc.T("files.ask_move", item.Name, destination),
            PcFileOp.Copy => Loc.T("files.ask_copy", item.Name, destination),
            _ => Loc.T("files.ask_recycle", item.Name),
        };
        int answer = ThemedDialog.Ask(this, Loc.T("winmenu.tab_files"), question,
            new DialogChoice(Loc.T("files.op_" + op.ToString().ToLowerInvariant()), Danger: op == PcFileOp.Recycle),
            new DialogChoice(Loc.T("dlg.no"), Secondary: true));
        if (answer != 0) return;

        // 1. ayak: simgeye git, yükü al. 2. ayak: hedefe taşı, orada işi yap.
        var pickup = new Point(item.Bounds.X + item.Bounds.Width / 2, item.Bounds.Bottom);
        var dropoff = FileDropPoint(op);
        StartDriveJob(vehicle, pickup, () =>
        {
            var carrier = driveJob?.Vehicle ?? vehicle ?? PickNearestVehicle(pickup);
            if (carrier != null) carrier.HasCargo = true;
            StartDriveJob(carrier, dropoff, () =>
            {
                if (carrier != null) carrier.HasCargo = false;
                DoFileOp(item, op, destination);
            }, v => HonkBurst(v, op == PcFileOp.Recycle ? Color.FromRgb(0x7C, 0xD9, 0x6B) : Color.FromRgb(0x3D, 0xA9, 0xFC)),
            WindowButtonRules.Timeout, null);
        }, v => { soundEngine?.PlayDrift(); SpawnSkidMark(v); }, WindowButtonRules.Timeout, Loc.T("msg.file_on_way", item.Name));
    }

    /// <summary>Geri Dönüşüm Kutusu simgesi masaüstündeyse oraya, değilse sol alttaki klasör noktasına.</summary>
    private Point FileDropPoint(PcFileOp op)
    {
        if (op == PcFileOp.Recycle)
        {
            var bin = lastDesktopIcons.FirstOrDefault(i =>
                i.Name != null && (i.Name.Contains("Geri Dönüşüm", StringComparison.OrdinalIgnoreCase) // loc:ignore
                                   || i.Name.Contains("Recycle", StringComparison.OrdinalIgnoreCase)
                                   || i.Name.Contains("Papierkorb", StringComparison.OrdinalIgnoreCase))); // loc:ignore
            if (!string.IsNullOrEmpty(bin.Name)) return new Point(bin.Bounds.X + bin.Bounds.Width / 2, bin.Bounds.Bottom);
        }
        return new Point(60, RenderCanvas.ActualHeight - 20);
    }

    private static bool IsFixedDrive(string path)
    {
        try
        {
            string root = Path.GetPathRoot(Path.GetFullPath(path));
            return !string.IsNullOrEmpty(root) && new DriveInfo(root).DriveType == DriveType.Fixed;
        }
        catch { return false; }
    }

    private void DoFileOp(DesktopItem item, PcFileOp op, string destination)
    {
        try
        {
            bool isDir = Directory.Exists(item.Path);
            if (!isDir && !File.Exists(item.Path))
            {
                ShowToast(Loc.T("msg.app_missing"));
                return;
            }

            switch (op)
            {
                case PcFileOp.Move:
                case PcFileOp.Copy:
                {
                    if (!PcFileRules.IsAllowedDestination(destination, ForbiddenRoots()) || !Directory.Exists(destination)) return;
                    string target = PcFileRules.UniqueName(destination, Path.GetFileName(item.Path), p => File.Exists(p) || Directory.Exists(p));
                    if (target == null) return;
                    if (op == PcFileOp.Copy) File.Copy(item.Path, target, overwrite: false);
                    else if (isDir) Directory.Move(item.Path, target);
                    else File.Move(item.Path, target, overwrite: false);
                    ShowToast(Loc.T(op == PcFileOp.Move ? "msg.file_moved" : "msg.file_copied", item.Name));
                    break;
                }
                case PcFileOp.Recycle:
                {
                    if (!PcFileRules.CanRecycle(item.Path, IsFixedDrive(item.Path))) return;
                    // FOF_ALLOWUNDO: Geri Dönüşüm Kutusu'na. FOF_WANTNUKEWARNING: kalıcı silinecekse Windows sorar.
                    var shOp = new SHFILEOPSTRUCT
                    {
                        wFunc = FoDelete,
                        pFrom = item.Path + "\0\0",
                        fFlags = (ushort)(FofAllowUndo | FofNoConfirmation | FofWantNukeWarning),
                    };
                    int result = SHFileOperation(ref shOp);
                    if (result == 0 && !shOp.fAnyOperationsAborted) ShowToast(Loc.T("msg.file_recycled", item.Name));
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            ShowToast(Loc.T("msg.file_failed", ex.Message));
        }
        finally
        {
            RefreshFilesList();
        }
    }

    /// <summary>Masaüstündeki öğelerden birini seçtirip işi başlatır (halka menüden).</summary>
    private void ChooseDesktopItemFor(Vehicle vehicle, PcFileOp op)
    {
        var items = DesktopFileItems();
        if (items.Count == 0)
        {
            ShowToast(Loc.T("pet.open_no_icons"));
            return;
        }
        ThemedDialog.Choose(this, Loc.T("files.op_" + op.ToString().ToLowerInvariant()), Loc.T("apps.search"), Loc.T("files.choose"),
            items.Select(i => i.Name).ToList(), index => RequestFileOp(vehicle, items[index], op));
    }

    private UIElement BuildFilesTab()
    {
        var body = new StackPanel();
        body.Children.Add(MenuHeader("files.desktop"));
        filesList = MenuList(170);
        body.Children.Add(filesList);
        var buttons = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        buttons.Children.Add(MenuButton("apps.open", (s, e) =>
        {
            if (filesList.SelectedItem is ListBoxItem { Tag: DesktopItem item }) RequestDesktopOpen(item.Path, item.Name, SelectedMenuVehicle());
        }));
        foreach (PcFileOp op in Enum.GetValues<PcFileOp>())
        {
            var o = op;
            var b = MenuButton("files.op_" + op.ToString().ToLowerInvariant(), (s, e) =>
            {
                if (filesList.SelectedItem is ListBoxItem { Tag: DesktopItem item }) RequestFileOp(SelectedMenuVehicle(), item, o);
            });
            if (op == PcFileOp.Recycle) b.Background = new SolidColorBrush(Color.FromRgb(0xFF, 0x4B, 0x4B));
            buttons.Children.Add(b);
        }
        buttons.Children.Add(MenuButton("winmenu.refresh", (s, e) => RefreshFilesList()));
        body.Children.Add(buttons);
        body.Children.Add(MenuNote("files.note"));
        RefreshFilesList();
        return body;
    }

    private void RefreshFilesList()
    {
        if (filesList == null) return;
        filesList.Items.Clear();
        foreach (var item in DesktopFileItems())
            filesList.Items.Add(new ListBoxItem { Content = item.Name, Tag = item });
    }
}
