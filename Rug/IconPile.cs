using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;

namespace Rug;

internal static class IconPile
{
    private const uint LVM_GETITEMCOUNT = 0x1004;
    private const uint LVM_SETITEMPOSITION = 0x100F;
    private const int GWL_STYLE = -16;
    private const long LVS_AUTOARRANGE = 0x0100;
    private const uint SMTO_ABORTIFHUNG = 0x0002;

    // Matches kColumns in rug_native (v1.1.0): rug_get_points returns the cloth grid row-major at this width.
    private const int ClothColumns = 44;

    // A grid cell must sit this far inside the cloth outline. The cloth keeps settling after the icons move and
    // lifts over their bumps, which shifts the silhouette a few pixels; the margin keeps every cell hidden.
    private const float CellMargin = 8f;

    // Resolution of the cloth coverage mask, in screen pixels.
    private const float MaskCell = 2f;

    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int left, top, right, bottom; }
    [DllImport("user32.dll")] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string? cls, string? title);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hWnd);

    public sealed class HomeData
    {
        public int Count { get; set; }
        public int[] X { get; set; } = Array.Empty<int>();
        public int[] Y { get; set; } = Array.Empty<int>();
        // True when the sweep turned "Align icons to grid" off so icons could share the small area under the
        // cloth; putting them back turns it on again, exactly as it was before the sweep.
        public bool ClearedSnap { get; set; }
    }

    private static string HomeFile => Path.Combine(AppSettings.DataDir, "icon-home.json");

    public static bool HasHome => File.Exists(HomeFile);

    private static HomeData? LoadHome()
    {
        try { return JsonSerializer.Deserialize<HomeData>(File.ReadAllText(HomeFile)); }
        catch (Exception) { return null; }
    }

    private static void SaveHome(HomeData home)
    {
        Directory.CreateDirectory(AppSettings.DataDir);
        File.WriteAllText(HomeFile, JsonSerializer.Serialize(home));
    }

    // clothPoints: the cloth vertices captured on the render thread (x, y, z; y is bottom-up screen space),
    // empty when unavailable. rugBounds is the cloth's projected bounding box (left, bottom, right, top).
    public static string? Pile(IntPtr desktopHost, int screenWidth, int screenHeight, float[] clothPoints, float[] rugBounds)
    {
        IntPtr listView = FindListView(desktopHost);
        if (listView == IntPtr.Zero) return Loc.IconNoDesktop;
        if ((GetWindowLongPtr(listView, GWL_STYLE).ToInt64() & LVS_AUTOARRANGE) != 0)
            return Loc.IconAutoArrange;

        if (ItemCount(listView) <= 0) return Loc.IconNone;
        if (!DesktopShell.TryReadIcons(out int[] x, out int[] y, out DesktopShell.IconLayout layout)) return Loc.IconReadFailed;
        int count = x.Length;
        if (count <= 0) return Loc.IconNone;

        bool hadHome = HasHome;
        HomeData home = hadHome
            ? LoadHome() ?? new HomeData { Count = count, X = x, Y = y }
            : new HomeData { Count = count, X = x, Y = y };
        bool needSaveHome = !hadHome;

        // With "Align icons to grid" on, Explorer rounds every position to the nearest grid cell (even with auto
        // arrange off) and pushes an icon out of a cell another one occupies. On a rotated or draped rug only a
        // handful of cells lie under the cloth, so icons cannot all fit. Turning FWF_SNAPTOGRID off for the sweep
        // lets icons sit at any pixel and overlap, and Restore turns it back on afterwards.
        bool snapOff = false;
        if (FolderFlags.TryGet(out uint flagsNow))
        {
            bool snapOn = (flagsNow & FolderFlags.SnapToGrid) != 0;
            if (!snapOn)
            {
                snapOff = true;
            }
            else if (FolderFlags.TrySetSnap(false))
            {
                snapOff = true;
                if (!home.ClearedSnap)
                {
                    home.ClearedSnap = true;
                    needSaveHome = true;
                }
            }
        }
        // First sweep: remember the original icon layout (after deciding about the grid flag).
        if (needSaveHome) SaveHome(home);

        GetWindowRect(listView, out RECT origin);
        int listW = origin.right - origin.left, listH = origin.bottom - origin.top;
        int cellW = Math.Max(1, layout.SpacingX), cellH = Math.Max(1, layout.SpacingY);
        int icon = (int)Math.Round(layout.IconSize * GetDpiForWindow(listView) / 96.0);

        // Targets are positions whose whole icon cell lies inside the cloth's actual draped silhouette. With the
        // grid off, a half-cell lattice covers the cloth evenly and icons may share spots when it is small; with
        // the grid on (flag could not be changed), only grid positions work and Explorer will not allow overlap.
        var cloth = ClothCoverage.TryCreate(clothPoints, screenWidth, screenHeight);
        int anchorX = GridAnchor(x, cellW), anchorY = GridAnchor(y, cellH);
        var candidates = cloth == null
            ? new List<(int X, int Y)>()
            : CellPositionsInCloth(cloth, origin, listW, listH, screenWidth, screenHeight, icon, cellW, cellH,
                snapOff ? Math.Max(1, cellW / 2) : cellW,
                snapOff ? Math.Max(1, cellH / 2) : cellH,
                anchorX, anchorY);

        var targets = new (int X, int Y)[count];
        if (candidates.Count == 0)
        {
            // No usable cloth geometry (or the cloth fits no whole cell): keep the previous centre-box fallback.
            PlaceInCentreBox(rugBounds, origin, screenWidth, screenHeight, targets);
        }
        else
        {
            var shuffled = new List<(int X, int Y)>(candidates);
            var rng = new Random();
            for (int i = shuffled.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
            }
            for (int i = 0; i < count; i++)
                targets[i] = shuffled[i % shuffled.Count];
        }

        int moved = 0;
        for (int i = 0; i < count; i++)
            if (SetPosition(listView, i, targets[i].X, targets[i].Y)) moved++;

        // Read the positions back and retry any icon that did not land where it was put.
        int missed = 0;
        if (moved > 0)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                Thread.Sleep(attempt == 0 ? 120 : 80);
                if (!DesktopShell.TryReadIcons(out int[] actualX, out int[] actualY, out _) || actualX.Length != count)
                {
                    missed = 0;
                    break;
                }
                var bad = new List<int>();
                for (int i = 0; i < count; i++)
                    if (Math.Abs(actualX[i] - targets[i].X) > 1 || Math.Abs(actualY[i] - targets[i].Y) > 1)
                        bad.Add(i);
                missed = bad.Count;
                if (missed == 0 || candidates.Count == 0 || attempt == 2) break;
                var rng = new Random();
                foreach (int i in bad)
                {
                    (int X, int Y) t = candidates[rng.Next(candidates.Count)];
                    targets[i] = t;
                    if (SetPosition(listView, i, t.X, t.Y)) moved++;
                }
            }
        }

        Diagnostics.Write(
            $"icon sweep geometry: items={count} grid={cellW}x{cellH} icon={icon} snapOff={snapOff} clothCells={candidates.Count} missed={missed}");
        if (moved == 0) return Loc.IconMoveFailed;
        if (missed > 0) return Loc.IconMoveFailed;
        return null;
    }

    public static string? Restore(IntPtr desktopHost)
    {
        if (!HasHome) return Loc.IconNoHome;
        HomeData? home = LoadHome();
        // The file is ours, but a damaged or edited one must not crash the restore.
        if (home?.X == null || home.Y == null || home.Count < 0 || home.X.Length < home.Count || home.Y.Length < home.Count)
            return Loc.IconHomeCorrupt;

        IntPtr listView = FindListView(desktopHost);
        if (listView == IntPtr.Zero) return Loc.IconNoDesktop;
        int count = ItemCount(listView);
        if (count != home.Count)
            return Loc.IconCountChanged;

        // Swept icons may overlap at the same pixel. With "Align icons to grid" on, putting them back one by one
        // would push neighbours out of occupied cells, so keep the grid off until every icon is at its old cell.
        bool snapWasOn = home.ClearedSnap;
        if (snapWasOn && FolderFlags.TryGet(out uint flagsNow) && (flagsNow & FolderFlags.SnapToGrid) != 0)
            FolderFlags.TrySetSnap(false);

        int restored = 0;
        for (int i = 0; i < count; i++)
            if (SetPosition(listView, i, home.X[i], home.Y[i])) restored++;
        if (restored == 0) return Loc.IconRestoreFailed;

        Thread.Sleep(120);
        if (DesktopShell.TryReadIcons(out int[] actualX, out int[] actualY, out _) && actualX.Length == count)
        {
            for (int i = 0; i < count; i++)
            {
                if (Math.Abs(actualX[i] - home.X[i]) > 1 || Math.Abs(actualY[i] - home.Y[i]) > 1)
                {
                    if (snapWasOn) FolderFlags.TrySetSnap(true);
                    return Loc.IconRestoreFailed;
                }
            }
        }
        if (snapWasOn) FolderFlags.TrySetSnap(true);
        File.Delete(HomeFile);
        return null;
    }

    private static IntPtr FindListView(IntPtr desktopHost)
    {
        IntPtr defView = FindWindowEx(desktopHost, IntPtr.Zero, "SHELLDLL_DefView", null);
        if (defView == IntPtr.Zero) return IntPtr.Zero;
        return FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
    }

    private static int ItemCount(IntPtr listView)
    {
        SendMessageTimeout(listView, LVM_GETITEMCOUNT, IntPtr.Zero, IntPtr.Zero, SMTO_ABORTIFHUNG, 200, out IntPtr count);
        return count.ToInt32();
    }

    private static bool SetPosition(IntPtr listView, int index, int x, int y)
    {
        int packed = ((y & 0xFFFF) << 16) | (x & 0xFFFF);
        SendMessageTimeout(listView, LVM_SETITEMPOSITION, new IntPtr(index), new IntPtr(packed), SMTO_ABORTIFHUNG, 200, out IntPtr ok);
        return ok != IntPtr.Zero;
    }

    // The old placement: random pixels in the middle 60 % of the cloth's bounding box.
    private static void PlaceInCentreBox(float[] rugBounds, RECT origin, int screenWidth, int screenHeight, (int X, int Y)[] targets)
    {
        float cx = (rugBounds[0] + rugBounds[2]) / 2f;
        float cy = (rugBounds[1] + rugBounds[3]) / 2f;
        float hw = (rugBounds[2] - rugBounds[0]) * 0.3f;
        float hh = (rugBounds[3] - rugBounds[1]) * 0.3f;
        int left = (int)(cx - hw) - origin.left;
        int right = (int)(cx + hw) - origin.left;
        int top = (screenHeight - (int)(cy + hh)) - origin.top;
        int bottom = (screenHeight - (int)(cy - hh)) - origin.top;
        var rng = new Random();
        for (int i = 0; i < targets.Length; i++)
            targets[i] = (rng.Next(left, Math.Max(left + 1, right)), rng.Next(top, Math.Max(top + 1, bottom)));
    }

    // Icons sit on a grid anchored at a fixed remainder modulo the spacing. The most common remainder is the
    // grid anchor.
    private static int GridAnchor(int[] positions, int spacing)
    {
        if (spacing <= 0 || positions.Length == 0) return 0;
        var counts = new Dictionary<int, int>();
        int best = 0, bestCount = 0;
        foreach (int v in positions)
        {
            int r = ((v % spacing) + spacing) % spacing;
            counts.TryGetValue(r, out int c);
            counts[r] = ++c;
            if (c > bestCount)
            {
                bestCount = c;
                best = r;
            }
        }
        return best;
    }

    // Every position on the (stepX, stepY) lattice anchored at (anchorX, anchorY) whose whole icon cell (icon
    // plus its label, the size of one grid cell) lies inside the cloth's projected silhouette.
    private static List<(int X, int Y)> CellPositionsInCloth(
        ClothCoverage cloth, RECT origin, int listW, int listH, int screenWidth, int screenHeight,
        int icon, int cellW, int cellH, int stepX, int stepY, int anchorX, int anchorY)
    {
        var cells = new List<(int X, int Y)>();
        float rectW = Math.Max(1, cellW - 1);
        // DesktopIcons.Scan measured the item rectangle the list view reports: (spacing.x - 1) wide, centred on
        // the icon (whose left edge is the item position) and starting at the item position.
        float insetX = (rectW - icon) / 2f;
        int startX = anchorX;
        while (startX - stepX >= insetX) startX -= stepX; // keep the first row/column at or past the left edge
        for (int py = anchorY; py < listH; py += stepY)
        {
            if (py < 0 || py + cellH > listH) continue;
            for (int px = startX; px < listW; px += stepX)
            {
                if (px < 0) continue;
                float boxLeft = origin.left + px - insetX;
                float boxRight = boxLeft + rectW;
                float boxTopDown = origin.top + py;
                float boxBottomDown = origin.top + py + cellH;
                float x0 = boxLeft - CellMargin;
                float x1 = boxRight + CellMargin;
                float y0 = screenHeight - boxBottomDown - CellMargin;
                float y1 = screenHeight - boxTopDown + CellMargin;
                if (x0 < 0 || y0 < 0 || x1 > screenWidth || y1 > screenHeight) continue;
                if (cloth.CoversRect(x0, y0, x1, y1)) cells.Add((px, py));
            }
        }
        return cells;
    }

    // The cloth's visible silhouette on screen, computed from its vertices with the same projection rug_native
    // uses (Camera::project) and its triangle grid (Cloth::Cloth). Rasterised into a small boolean mask so a
    // rectangle can be checked for full coverage in O(cells).
    private sealed class ClothCoverage
    {
        private readonly bool[] _mask;
        private readonly int _cols, _rows;
        private readonly float _originX, _originY;
        private readonly float _minX, _minY, _maxX, _maxY;

        private ClothCoverage(bool[] mask, int cols, int rows, float originX, float originY,
            float minX, float minY, float maxX, float maxY)
        {
            _mask = mask;
            _cols = cols;
            _rows = rows;
            _originX = originX;
            _originY = originY;
            _minX = minX;
            _minY = minY;
            _maxX = maxX;
            _maxY = maxY;
        }

        public static ClothCoverage? TryCreate(float[] points, int screenWidth, int screenHeight)
        {
            if (points.Length < 3) return null;
            int vertexCount = points.Length / 3;
            if (vertexCount < ClothColumns * 2 || vertexCount % ClothColumns != 0) return null;
            int ny = vertexCount / ClothColumns;

            float D = Math.Max(screenWidth, screenHeight) * 1.15f;
            float cx = screenWidth / 2f, cy = screenHeight / 2f;
            var px = new float[vertexCount];
            var py = new float[vertexCount];
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < vertexCount; i++)
            {
                float z = points[i * 3 + 2];
                float w = (D - z) / D;
                if (!float.IsFinite(w) || w <= 0.01f) return null;
                float x = cx + (points[i * 3] - cx) / w;
                float y = cy + (points[i * 3 + 1] - cy) / w;
                if (!float.IsFinite(x) || !float.IsFinite(y)) return null;
                px[i] = x;
                py[i] = y;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
            minX = Math.Max(minX, 0f);
            minY = Math.Max(minY, 0f);
            maxX = Math.Min(maxX, screenWidth);
            maxY = Math.Min(maxY, screenHeight);
            if (minX >= maxX || minY >= maxY) return null;

            int cols = (int)MathF.Ceiling((maxX - minX) / MaskCell);
            int rows = (int)MathF.Ceiling((maxY - minY) / MaskCell);
            if (cols <= 0 || rows <= 0 || (long)cols * rows > 4_000_000) return null;

            var mask = new bool[cols * rows];
            for (int j = 0; j < ny - 1; j++)
            {
                for (int i = 0; i < ClothColumns - 1; i++)
                {
                    int a = j * ClothColumns + i, b = a + 1, c = a + ClothColumns, d = c + 1;
                    if (((i + j) & 1) == 0)
                    {
                        Mark(mask, cols, rows, minX, minY, px, py, a, b, d);
                        Mark(mask, cols, rows, minX, minY, px, py, a, d, c);
                    }
                    else
                    {
                        Mark(mask, cols, rows, minX, minY, px, py, a, b, c);
                        Mark(mask, cols, rows, minX, minY, px, py, b, d, c);
                    }
                }
            }
            return new ClothCoverage(mask, cols, rows, minX, minY, minX, minY, maxX, maxY);
        }

        private static void Mark(bool[] mask, int cols, int rows, float ox, float oy,
            float[] px, float[] py, int a, int b, int c)
        {
            float ax = px[a], ay = py[a], bx = px[b], by = py[b], dx = px[c], dy = py[c];
            float den = (bx - ax) * (dy - ay) - (dx - ax) * (by - ay);
            if (MathF.Abs(den) < 1e-6f) return;
            float triMinX = MathF.Min(ax, MathF.Min(bx, dx)), triMaxX = MathF.Max(ax, MathF.Max(bx, dx));
            float triMinY = MathF.Min(ay, MathF.Min(by, dy)), triMaxY = MathF.Max(ay, MathF.Max(by, dy));
            int i0 = Math.Clamp((int)MathF.Floor((triMinX - ox) / MaskCell), 0, cols - 1);
            int i1 = Math.Clamp((int)MathF.Ceiling((triMaxX - ox) / MaskCell) - 1, 0, cols - 1);
            int j0 = Math.Clamp((int)MathF.Floor((triMinY - oy) / MaskCell), 0, rows - 1);
            int j1 = Math.Clamp((int)MathF.Ceiling((triMaxY - oy) / MaskCell) - 1, 0, rows - 1);
            float v0x = bx - ax, v0y = by - ay, v1x = dx - ax, v1y = dy - ay;
            for (int j = j0; j <= j1; j++)
            {
                float sy = oy + (j + 0.5f) * MaskCell;
                for (int i = i0; i <= i1; i++)
                {
                    float sx = ox + (i + 0.5f) * MaskCell;
                    float v2x = sx - ax, v2y = sy - ay;
                    float u = (v2x * v1y - v1x * v2y) / den;
                    float v = (v0x * v2y - v2x * v0y) / den;
                    if (u >= -1e-4f && v >= -1e-4f && u + v <= 1.0001f)
                        mask[j * cols + i] = true;
                }
            }
        }

        // True when every mask cell touching the rectangle (bottom-up screen coordinates) is covered by cloth.
        public bool CoversRect(float x0, float y0, float x1, float y1)
        {
            if (x0 < _minX || y0 < _minY || x1 > _maxX || y1 > _maxY) return false;
            int i0 = Math.Max(0, (int)MathF.Floor((x0 - _originX) / MaskCell));
            int i1 = Math.Min(_cols - 1, (int)MathF.Ceiling((x1 - _originX) / MaskCell) - 1);
            int j0 = Math.Max(0, (int)MathF.Floor((y0 - _originY) / MaskCell));
            int j1 = Math.Min(_rows - 1, (int)MathF.Ceiling((y1 - _originY) / MaskCell) - 1);
            if (i0 > i1 || j0 > j1) return false;
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                    if (!_mask[j * _cols + i]) return false;
            return true;
        }
    }

    // Reads and writes the desktop view's FWF_SNAPTOGRID ("Align icons to grid") through the Shell's documented
    // IFolderView2, reached from IShellWindows just as rug_native gets the item positions. A brief STA thread is
    // used because the Shell automation objects are apartment-threaded.
    private static class FolderFlags
    {
        public const uint SnapToGrid = 0x00000004;

        private static readonly Guid ClsidShellWindows = new("9BA05972-F6A8-11CF-A442-00A0C90A8F39");
        private static readonly Guid IidShellWindows = new("85CB6900-4D95-11CF-960C-0080C7F4EE85");
        private static readonly Guid IidServiceProvider = new("6D5140C1-7436-11CE-8034-00AA006009FA");
        private static readonly Guid SidTopLevelBrowser = new("4C96BE40-915C-11CF-99D3-00AA004AE837");
        private static readonly Guid IidShellBrowser = new("000214E2-0000-0000-C000-000000000046");
        private static readonly Guid IidFolderView2 = new("1AF3A467-214F-4298-908E-06B03E0B39F9");

        [DllImport("ole32.dll")] private static extern int CoInitializeEx(IntPtr reserved, uint coInit);
        [DllImport("ole32.dll")] private static extern void CoUninitialize();
        [DllImport("ole32.dll")] private static extern int CoCreateInstance(ref Guid clsid, IntPtr outer, uint ctx, ref Guid iid, out IntPtr ppv);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int FindWindowSwFn(IntPtr self, IntPtr pvarLoc, IntPtr pvarLocRoot, int swClass, out int pHwnd, int swfwOptions, out IntPtr ppdispOut);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int QueryServiceFn(IntPtr self, ref Guid guidService, ref Guid riid, out IntPtr ppv);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int QueryActiveShellViewFn(IntPtr self, out IntPtr ppshv);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetFolderFlagsFn(IntPtr self, out uint flags);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SetFolderFlagsFn(IntPtr self, uint mask, uint flags);

        private sealed class ViewRefs : IDisposable
        {
            private readonly List<IntPtr> _refs = new();
            public IntPtr FolderView2 { get; set; }
            public void Add(IntPtr p) { if (p != IntPtr.Zero) _refs.Add(p); }
            public void Dispose()
            {
                for (int i = _refs.Count - 1; i >= 0; i--) Marshal.Release(_refs[i]);
            }
        }

        private static T Fn<T>(IntPtr obj, int slot) where T : Delegate
        {
            IntPtr vtbl = Marshal.ReadIntPtr(obj);
            IntPtr fn = Marshal.ReadIntPtr(vtbl, slot * IntPtr.Size);
            return Marshal.GetDelegateForFunctionPointer<T>(fn);
        }

        private static ViewRefs? OpenView()
        {
            var refs = new ViewRefs();
            Guid clsid = ClsidShellWindows, iid = IidShellWindows;
            if (CoCreateInstance(ref clsid, IntPtr.Zero, 0x17, ref iid, out IntPtr shellWindows) != 0 || shellWindows == IntPtr.Zero)
                return null;
            refs.Add(shellWindows);

            IntPtr varLoc = Marshal.AllocHGlobal(32), varRoot = Marshal.AllocHGlobal(32);
            try
            {
                for (int i = 0; i < 32; i++)
                {
                    Marshal.WriteByte(varLoc, i, 0);
                    Marshal.WriteByte(varRoot, i, 0);
                }
                Marshal.WriteInt16(varLoc, 0, 3);   // VT_I4
                Marshal.WriteInt32(varLoc, 8, 0);   // CSIDL_DESKTOP
                if (Fn<FindWindowSwFn>(shellWindows, 15)(shellWindows, varLoc, varRoot, 8, out _, 1, out IntPtr dispatch) != 0 ||
                    dispatch == IntPtr.Zero)
                    return null;
                refs.Add(dispatch);

                Guid sp = IidServiceProvider;
                if (Marshal.QueryInterface(dispatch, ref sp, out IntPtr provider) != 0 || provider == IntPtr.Zero)
                    return null;
                refs.Add(provider);

                Guid sid = SidTopLevelBrowser, sb = IidShellBrowser;
                if (Fn<QueryServiceFn>(provider, 3)(provider, ref sid, ref sb, out IntPtr browser) != 0 || browser == IntPtr.Zero)
                    return null;
                refs.Add(browser);

                if (Fn<QueryActiveShellViewFn>(browser, 15)(browser, out IntPtr shellView) != 0 || shellView == IntPtr.Zero)
                    return null;
                refs.Add(shellView);

                Guid fv2 = IidFolderView2;
                if (Marshal.QueryInterface(shellView, ref fv2, out IntPtr view2) != 0 || view2 == IntPtr.Zero)
                    return null;
                refs.Add(view2);
                refs.FolderView2 = view2;
                return refs;
            }
            finally
            {
                Marshal.FreeHGlobal(varLoc);
                Marshal.FreeHGlobal(varRoot);
            }
        }

        private static void OnSta(Action action)
        {
            var thread = new Thread(() =>
            {
                int hr = CoInitializeEx(IntPtr.Zero, 0x2);
                try { action(); }
                catch (Exception) { }
                finally { if (hr >= 0) CoUninitialize(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            thread.Join(4000);
        }

        public static bool TryGet(out uint flags)
        {
            uint value = 0;
            bool ok = false;
            OnSta(() =>
            {
                using ViewRefs? refs = OpenView();
                if (refs == null) return;
                ok = Fn<GetFolderFlagsFn>(refs.FolderView2, 25)(refs.FolderView2, out value) == 0;
            });
            flags = value;
            return ok;
        }

        // mask: SetCurrentFolderFlags takes the mask of FOLDERFLAGS bits to apply and their new values.
        public static bool TrySetSnap(bool on)
        {
            bool ok = false;
            OnSta(() =>
            {
                using ViewRefs? refs = OpenView();
                if (refs == null) return;
                ok = Fn<SetFolderFlagsFn>(refs.FolderView2, 24)(refs.FolderView2, SnapToGrid, on ? SnapToGrid : 0u) == 0;
            });
            return ok;
        }
    }
}
