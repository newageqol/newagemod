using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal sealed class ReportKeys : MonoBehaviour
    {
        private float _next;

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            if (!Input.GetKey(KeyCode.LeftControl) && !Input.GetKey(KeyCode.RightControl)) return;
            if (!Input.GetKeyDown(KeyCode.V)) return;
            _next = Time.unscaledTime + 0.4f;
            Report.Paste();
        }
    }

    internal sealed class Grab
    {
        internal string Name;
        internal byte[] Data;
        internal string Path;
    }

    internal static class Clipboard
    {
        private const uint CfDib = 8;
        private const uint CfDrop = 15;
        private const int Biggest = 64 * 1024 * 1024;
        private const int Widest = 8192;
        private const int Chars = 8192;

        [DllImport("user32.dll")]
        private static extern bool OpenClipboard(IntPtr owner);

        [DllImport("user32.dll")]
        private static extern bool CloseClipboard();

        [DllImport("user32.dll")]
        private static extern IntPtr GetClipboardData(uint format);

        [DllImport("user32.dll")]
        private static extern bool IsClipboardFormatAvailable(uint format);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterClipboardFormat(string name);

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        [DllImport("kernel32.dll")]
        private static extern IntPtr GlobalLock(IntPtr handle);

        [DllImport("kernel32.dll")]
        private static extern bool GlobalUnlock(IntPtr handle);

        [DllImport("kernel32.dll")]
        private static extern UIntPtr GlobalSize(IntPtr handle);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern uint DragQueryFile(IntPtr drop, uint at, StringBuilder name, uint room);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Dialog
        {
            public int Size;
            public IntPtr Owner;
            public IntPtr Instance;
            public string Filter;
            public string CustomFilter;
            public int CustomFilterRoom;
            public int FilterIndex;
            public IntPtr File;
            public int FileRoom;
            public string FileTitle;
            public int FileTitleRoom;
            public string StartDir;
            public string Title;
            public int Flags;
            public short FileOffset;
            public short ExtensionOffset;
            public string DefExtension;
            public IntPtr Data;
            public IntPtr Hook;
            public string TemplateName;
            public IntPtr Reserved1;
            public int Reserved2;
            public int FlagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetOpenFileName(ref Dialog dialog);

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetSaveFileName(ref Dialog dialog);

        [DllImport("comdlg32.dll")]
        private static extern int CommDlgExtendedError();

        internal static List<Grab> Take()
        {
            var got = new List<Grab>();
            if (!OpenClipboard(IntPtr.Zero)) return got;
            try
            {
                uint png = RegisterClipboardFormat("PNG");
                if (png != 0 && IsClipboardFormatAvailable(png))
                {
                    var data = Bytes(GetClipboardData(png), Biggest);
                    if (data != null) { got.Add(new Grab { Name = Stamp("png"), Data = data }); return got; }
                }
                if (IsClipboardFormatAvailable(CfDib))
                {
                    var handle = GetClipboardData(CfDib);
                    if (Fits(handle))
                    {
                        var data = Bytes(handle, Biggest);
                        var made = data != null ? Draw(data) : null;
                        if (made != null) { got.Add(new Grab { Name = Stamp("png"), Data = made }); return got; }
                    }
                }
                if (IsClipboardFormatAvailable(CfDrop))
                {
                    var drop = GetClipboardData(CfDrop);
                    if (drop != IntPtr.Zero)
                    {
                        uint count = DragQueryFile(drop, 0xFFFFFFFF, null, 0);
                        for (uint i = 0; i < count && i < 12; i++)
                        {
                            var name = new StringBuilder(1024);
                            if (DragQueryFile(drop, i, name, 1024) == 0) continue;
                            string path = name.ToString();
                            if (path.Length == 0) continue;
                            got.Add(new Grab { Name = System.IO.Path.GetFileName(path), Path = path });
                        }
                    }
                }
            }
            finally { CloseClipboard(); }
            return got;
        }

        internal static List<string> Ask() =>
            Ask(Lang.T("Картинки и журналы") + "\0*.png;*.jpg;*.jpeg;*.gif;*.log;*.txt\0" + Lang.T("Все файлы") + "\0*.*\0\0",
                Lang.T("Что приложить к отчёту"), null, true);

        internal static string AskOne(string filter, string title, string start)
        {
            var got = Ask(filter, title, start, false, null, null);
            return got.Count > 0 ? got[0] : null;
        }

        internal static string AskSave(string filter, string title, string start, string name, string ext)
        {
            var got = Ask(filter, title, start, false, name ?? "", ext);
            return got.Count > 0 ? got[0] : null;
        }

        private static List<string> Ask(string filter, string title, string start, bool many) => Ask(filter, title, start, many, null, null);

        private static List<string> Ask(string filter, string title, string start, bool many, string name, string ext)
        {
            bool save = name != null;
            var got = new List<string>();
            IntPtr room = Marshal.AllocHGlobal(Chars * 2);
            try
            {
                for (int i = 0; i < Chars * 2; i++) Marshal.WriteByte(room, i, 0);
                if (save && name.Length > 0 && name.Length < Chars - 1)
                    for (int i = 0; i < name.Length; i++) Marshal.WriteInt16(room, i * 2, name[i]);
                var dialog = new Dialog
                {
                    Owner = GetActiveWindow(),
                    Filter = filter,
                    File = room,
                    FileRoom = Chars,
                    FileTitle = new string('\0', 256),
                    FileTitleRoom = 256,
                    StartDir = string.IsNullOrEmpty(start) ? null : start,
                    Title = title,
                    Flags = save ? 0x0008080E : many ? 0x00081A0C : 0x0008180C,
                    DefExtension = save ? ext : null,
                };
                dialog.Size = Marshal.SizeOf(dialog);
                Journal.Trace("[report] opening file picker, owner window " + dialog.Owner);
                if (!(save ? GetSaveFileName(ref dialog) : GetOpenFileName(ref dialog)))
                {
                    int trouble = CommDlgExtendedError();
                    if (trouble != 0) Journal.Warn("[report] file picker did not open, code 0x" + trouble.ToString("X"));
                    else Journal.Trace("[report] picker closed without a choice");
                    return got;
                }

                var parts = new List<string>();
                int at = 0;
                while (at < Chars)
                {
                    string one = Marshal.PtrToStringUni(IntPtr.Add(room, at * 2));
                    if (string.IsNullOrEmpty(one)) break;
                    parts.Add(one);
                    at += one.Length + 1;
                }
                if (parts.Count == 1) got.Add(parts[0]);
                else for (int i = 1; i < parts.Count && i <= 12; i++) got.Add(System.IO.Path.Combine(parts[0], parts[i]));
            }
            catch (Exception e) { Journal.Warn("[report] file picker: " + e.Message); }
            finally { Marshal.FreeHGlobal(room); }
            return got;
        }

        private static string Stamp(string kind)
        {
            return "картинка_" + DateTime.Now.ToString("HH-mm-ss") + "." + kind;
        }

        private static byte[] Bytes(IntPtr handle, int cap)
        {
            if (handle == IntPtr.Zero) return null;
            var at = GlobalLock(handle);
            if (at == IntPtr.Zero) return null;
            try
            {
                ulong size = GlobalSize(handle).ToUInt64();
                if (size == 0UL) return null;
                if (size > (ulong)cap)
                {
                    Journal.Trace("[report] clipboard holds " + (size / 1024UL / 1024UL) + " MB, too much, skipping");
                    return null;
                }
                var data = new byte[(int)size];
                Marshal.Copy(at, data, 0, data.Length);
                return data;
            }
            finally { GlobalUnlock(handle); }
        }

        private static bool Fits(IntPtr handle)
        {
            if (handle == IntPtr.Zero) return false;
            var at = GlobalLock(handle);
            if (at == IntPtr.Zero) return false;
            try
            {
                ulong size = GlobalSize(handle).ToUInt64();
                if (size < 40UL || size > (ulong)Biggest)
                {
                    Journal.Trace("[report] clipboard image is " + size + " bytes, skipping");
                    return false;
                }
                var head = new byte[40];
                Marshal.Copy(at, head, 0, head.Length);
                int wide = BitConverter.ToInt32(head, 4);
                int high = BitConverter.ToInt32(head, 8);
                int bits = BitConverter.ToInt16(head, 14);
                if (wide <= 0 || wide > Widest || high == 0 || Math.Abs(high) > Widest)
                {
                    Journal.Trace("[report] clipboard image " + wide + "×" + high + ", skipping");
                    return false;
                }
                if (bits != 24 && bits != 32)
                {
                    Journal.Trace("[report] clipboard image is " + bits + " bits, skipping");
                    return false;
                }
                return true;
            }
            catch (Exception e) { Journal.Caught("[report] image header: " + e.Message); return false; }
            finally { GlobalUnlock(handle); }
        }

        private static byte[] Draw(byte[] dib)
        {
            Texture2D pic = null;
            try
            {
                if (dib.Length < 40) return null;
                int head = BitConverter.ToInt32(dib, 0);
                int wide = BitConverter.ToInt32(dib, 4);
                int high = BitConverter.ToInt32(dib, 8);
                int bits = BitConverter.ToInt16(dib, 14);
                int packed = BitConverter.ToInt32(dib, 16);
                if (wide <= 0 || wide > Widest || high == 0 || Math.Abs(high) > Widest) return null;
                if (bits != 24 && bits != 32) return null;
                if (packed != 0 && packed != 3) return null;

                bool up = high > 0;
                int rows = Math.Abs(high);
                int from = head + (packed == 3 && head == 40 ? 12 : 0);
                int step = ((wide * bits / 8) + 3) / 4 * 4;
                if (from + step * rows > dib.Length) return null;

                pic = new Texture2D(wide, rows, TextureFormat.RGB24, false);
                var line = new Color32[wide];
                for (int y = 0; y < rows; y++)
                {
                    int at = from + step * y;
                    for (int x = 0; x < wide; x++)
                    {
                        int p = at + x * (bits / 8);
                        line[x] = new Color32(dib[p + 2], dib[p + 1], dib[p], 255);
                    }
                    pic.SetPixels32(0, up ? y : rows - 1 - y, wide, 1, line);
                }
                pic.Apply();
                return pic.EncodeToPNG();
            }
            catch (Exception e) { Journal.Caught("[report] clipboard image: " + e.Message); return null; }
            finally { if (pic != null) UnityEngine.Object.Destroy(pic); }
        }
    }
}
