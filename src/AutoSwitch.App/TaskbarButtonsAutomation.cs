using System.Runtime.InteropServices;

namespace AutoSwitch.App;

/// <summary>
/// タスクバーのアプリのボタンの右端を、UI Automation の COM（IUIAutomation）で調べる。
/// WPF のマネージドの UI Automation（System.Windows.Automation）の代わり。WPF を同梱せずに済み、
/// 測るたびの要素はすぐ Release するので、GC を待たずに COM の参照を手放せる。
///
/// インターフェースは使うメソッドだけを、vtable の位置（スロット番号）で直接呼ぶ。
/// スロット番号は Windows の公式メタデータ（Microsoft.Windows.SDK.Win32Metadata の Windows.Win32.winmd）の
/// メソッドの並びから数えた（IUnknown の 3 つを含む 0 始まり）。
///
/// CUIAutomation はどのスレッドからも呼べる（free-threaded）。測定はスレッドプール（MTA）から、
/// 重ならずに呼ばれる（TaskbarBatteryOverlay の _measuring）ので、最初に作ったものを使い回す。
/// プロセスの終わりまで持ち続ける。
/// </summary>
internal sealed unsafe class TaskbarButtonsAutomation
{
    private static readonly Guid ClsidCUIAutomation = new("FF48DBA4-60EF-4201-AA87-54103EEF594E");
    private static readonly Guid IidIUIAutomation = new("30CBE57D-D9D0-452A-AB13-7AC5AC4825EE");

    private const uint ClsctxInprocServer = 0x1;
    private const int UiaBoundingRectanglePropertyId = 30001;
    private const int UiaClassNamePropertyId = 30012;
    private const int TreeScopeDescendants = 0x4;
    private const int AutomationElementModeNone = 0;
    private const ushort VtBstr = 8;

    // IUIAutomation
    private const int SlotElementFromHandle = 6;
    private const int SlotCreateCacheRequest = 20;
    private const int SlotCreatePropertyCondition = 23;
    // IUIAutomationCacheRequest
    private const int SlotAddProperty = 3;
    private const int SlotPutAutomationElementMode = 11;
    // IUIAutomationElement
    private const int SlotFindAllBuildCache = 8;
    private const int SlotGetCachedBoundingRectangle = 75;
    // IUIAutomationElementArray
    private const int SlotGetLength = 3;
    private const int SlotGetElement = 4;
    // IUnknown
    private const int SlotRelease = 2;

    private readonly object _gate = new();
    private nint _automation;
    private nint _cacheRequest;
    private nint _condition;

    /// <summary>
    /// taskbar の子孫のうち、クラス名が buttonClass の要素の右端で、最も右のもの。1 つも無ければ null。
    /// 画面に出ていない（幅が 0 以下の）ボタンは数えない。失敗は COMException などの例外で知らせる。
    /// </summary>
    public int? FindRightmost(nint taskbar, string buttonClass)
    {
        lock (_gate)
        {
            EnsureCreated(buttonClass);

            nint root = 0;
            nint found = 0;
            try
            {
                // root は取り寄せの外（キャッシュなし）で取る。いまの実装と同じ順番
                Check(((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)Slot(_automation, SlotElementFromHandle))(_automation, taskbar, &root));
                // 位置はまとめて取り寄せる。1 つずつ問い合わせると、数え終わる前に消えたボタンで失敗する
                Check(((delegate* unmanaged[Stdcall]<nint, int, nint, nint, nint*, int>)Slot(root, SlotFindAllBuildCache))(root, TreeScopeDescendants, _condition, _cacheRequest, &found));
                if (found == 0)
                {
                    return null;
                }

                int length;
                Check(((delegate* unmanaged[Stdcall]<nint, int*, int>)Slot(found, SlotGetLength))(found, &length));

                int? right = null;
                for (var i = 0; i < length; i++)
                {
                    nint element = 0;
                    try
                    {
                        Check(((delegate* unmanaged[Stdcall]<nint, int, nint*, int>)Slot(found, SlotGetElement))(found, i, &element));
                        NativeMethods.RECT bounds;
                        Check(((delegate* unmanaged[Stdcall]<nint, NativeMethods.RECT*, int>)Slot(element, SlotGetCachedBoundingRectangle))(element, &bounds));
                        // 画面に出ていないボタンは空の矩形になる
                        if (bounds.Right - bounds.Left <= 0)
                        {
                            continue;
                        }

                        right = right is null ? bounds.Right : Math.Max(right.Value, bounds.Right);
                    }
                    finally
                    {
                        Release(element);
                    }
                }

                return right;
            }
            finally
            {
                Release(found);
                Release(root);
            }
        }
    }

    private void EnsureCreated(string buttonClass)
    {
        if (_automation != 0)
        {
            return;
        }

        nint automation = 0;
        nint cacheRequest = 0;
        nint condition = 0;
        var bstr = Marshal.StringToBSTR(buttonClass);
        try
        {
            Check(CoCreateInstance(in ClsidCUIAutomation, 0, ClsctxInprocServer, in IidIUIAutomation, out automation));

            Check(((delegate* unmanaged[Stdcall]<nint, nint*, int>)Slot(automation, SlotCreateCacheRequest))(automation, &cacheRequest));
            Check(((delegate* unmanaged[Stdcall]<nint, int, int>)Slot(cacheRequest, SlotAddProperty))(cacheRequest, UiaBoundingRectanglePropertyId));
            // 要素への参照は持たず、取り寄せた値だけを持つ（いまの AutomationElementMode.None と同じ）
            Check(((delegate* unmanaged[Stdcall]<nint, int, int>)Slot(cacheRequest, SlotPutAutomationElementMode))(cacheRequest, AutomationElementModeNone));

            var value = new Variant { VarType = VtBstr, Data = bstr };
            Check(((delegate* unmanaged[Stdcall]<nint, int, Variant, nint*, int>)Slot(automation, SlotCreatePropertyCondition))(automation, UiaClassNamePropertyId, value, &condition));

            _automation = automation;
            _cacheRequest = cacheRequest;
            _condition = condition;
            automation = cacheRequest = condition = 0;
        }
        finally
        {
            // 条件は値を写して持つので、BSTR はここで手放してよい
            Marshal.FreeBSTR(bstr);
            Release(condition);
            Release(cacheRequest);
            Release(automation);
        }
    }

    private static void* Slot(nint instance, int slot) => (*(void***)instance)[slot];

    private static void Release(nint instance)
    {
        if (instance != 0)
        {
            ((delegate* unmanaged[Stdcall]<nint, uint>)Slot(instance, SlotRelease))(instance);
        }
    }

    private static void Check(int hresult)
    {
        if (hresult < 0)
        {
            Marshal.ThrowExceptionForHR(hresult);
        }
    }

    [DllImport("ole32.dll")]
    private static extern int CoCreateInstance(in Guid clsid, nint outer, uint context, in Guid iid, out nint instance);

    /// <summary>VARIANT（x64 で 24 バイト）。BSTR しか渡さないので、共用体は先頭のポインタだけを使う。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Variant
    {
        public ushort VarType;
        public ushort Reserved1;
        public ushort Reserved2;
        public ushort Reserved3;
        public nint Data;
        public nint Data2;
    }
}
