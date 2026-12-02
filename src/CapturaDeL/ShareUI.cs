using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace CapturaDeL
{
    /// <summary>Ventana «Compartir» de Windows (correo, Teams, WhatsApp, Cercano…) para la imagen.</summary>
    public static class ShareUI
    {
        [ComImport]
        [Guid("3A3DCD6C-3EAB-43DC-BCDE-45671CE800C8")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDataTransferManagerInterop
        {
            IntPtr GetForWindow([In] IntPtr appWindow, [In] ref Guid riid);
            void ShowShareUIForWindow(IntPtr appWindow);
        }

        static readonly Guid DtmIid = new Guid(0xa5caee9b, 0x8708, 0x49d1, 0x8d, 0x36, 0x67, 0xd2, 0x5a, 0x8d, 0xa0, 0x0c);

        public static bool Show(Window w, string path, string title)
        {
            try
            {
                var hwnd = new WindowInteropHelper(w).EnsureHandle();
                var interop = Windows.ApplicationModel.DataTransfer.DataTransferManager.As<IDataTransferManagerInterop>();
                var iid = DtmIid;
                var dtm = Windows.ApplicationModel.DataTransfer.DataTransferManager.FromAbi(interop.GetForWindow(hwnd, ref iid));
                Windows.Foundation.TypedEventHandler<Windows.ApplicationModel.DataTransfer.DataTransferManager, Windows.ApplicationModel.DataTransfer.DataRequestedEventArgs> handler = null;
                handler = async (s, args) =>
                {
                    dtm.DataRequested -= handler;
                    var def = args.Request.GetDeferral();
                    try
                    {
                        args.Request.Data.Properties.Title = title;
                        var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(path);
                        args.Request.Data.SetStorageItems(new Windows.Storage.IStorageItem[] { file });
                    }
                    catch { }
                    finally { def.Complete(); }
                };
                dtm.DataRequested += handler;
                interop.ShowShareUIForWindow(hwnd);
                return true;
            }
            catch (Exception ex) { AppInfo.Log("Compartir: " + ex.Message); return false; }
        }
    }
}
