using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace SSS.Utilities
{
    /// <summary>
    /// 管理者権限で動作している本アプリから、昇格していないプロセスを起動して標準出力を受け取る。
    /// シェル（explorer.exe）を親プロセスに指定することで、子プロセスはシェルのトークンを引き継ぐ。
    /// ユーザーが書き換え可能な場所にある exe を管理者権限で実行しないために使う。
    /// 昇格を外せない場合は例外を投げる（昇格したまま起動することはしない）。
    /// </summary>
    public static class UnelevatedProcess
    {
        /// <returns>終了コードと標準出力。タイムアウトした場合は <see cref="TimeoutException"/>。</returns>
        public static (int ExitCode, string Output) Run(string exePath, string arguments, string workingDirectory, TimeSpan timeout)
        {
            IntPtr shellWindow = GetShellWindow();
            if (shellWindow == IntPtr.Zero) throw new InvalidOperationException("No shell window.");
            GetWindowThreadProcessId(shellWindow, out uint shellPid);

            using var shell = OpenProcess(PROCESS_CREATE_PROCESS | PROCESS_DUP_HANDLE | PROCESS_QUERY_LIMITED_INFORMATION, false, shellPid);
            if (shell.IsInvalid) throw new Win32Exception();
            if (IsElevated(shell)) throw new InvalidOperationException("The shell is elevated.");

            if (!CreatePipe(out SafeFileHandle readPipe, out SafeFileHandle writePipe, IntPtr.Zero, 0)) throw new Win32Exception();
            using (readPipe)
            using (writePipe)
            using (var nul = File.OpenHandle("NUL", FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
            {
                // 親プロセスを差し替えた場合、ハンドルは新しい親から継承されるため、シェル側に複製する
                IntPtr childOut = IntPtr.Zero, childNul = IntPtr.Zero;
                IntPtr attributes = IntPtr.Zero, parentValue = IntPtr.Zero, handleValues = IntPtr.Zero;
                bool attributesReady = false;
                var process = new PROCESS_INFORMATION();
                try
                {
                    childOut = DuplicateInto(shell, writePipe);
                    childNul = DuplicateInto(shell, nul);

                    IntPtr size = IntPtr.Zero;
                    InitializeProcThreadAttributeList(IntPtr.Zero, 2, 0, ref size);
                    attributes = Marshal.AllocHGlobal(size);
                    if (!InitializeProcThreadAttributeList(attributes, 2, 0, ref size)) throw new Win32Exception();
                    attributesReady = true;

                    parentValue = Marshal.AllocHGlobal(IntPtr.Size);
                    Marshal.WriteIntPtr(parentValue, shell.DangerousGetHandle());
                    SetAttribute(attributes, PROC_THREAD_ATTRIBUTE_PARENT_PROCESS, parentValue, IntPtr.Size);

                    // シェルの他の継承可能ハンドルは引き継がせない
                    handleValues = Marshal.AllocHGlobal(IntPtr.Size * 2);
                    Marshal.WriteIntPtr(handleValues, 0, childOut);
                    Marshal.WriteIntPtr(handleValues, IntPtr.Size, childNul);
                    SetAttribute(attributes, PROC_THREAD_ATTRIBUTE_HANDLE_LIST, handleValues, IntPtr.Size * 2);

                    var startup = new STARTUPINFOEX { lpAttributeList = attributes };
                    startup.StartupInfo.cb = Marshal.SizeOf<STARTUPINFOEX>();
                    startup.StartupInfo.dwFlags = STARTF_USESTDHANDLES;
                    startup.StartupInfo.hStdInput = childNul;
                    startup.StartupInfo.hStdOutput = childOut;
                    startup.StartupInfo.hStdError = childNul;

                    // cmd.exe を挟んで起動する。昇格プロセスが直接起動した子は自分自身の情報を
                    // 参照できないことがある（whoami.exe で確認）が、昇格していない cmd の子なら問題ない。
                    string cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
                    var commandLine = new StringBuilder($"\"{cmd}\" /d /s /c \"\"{exePath}\" {arguments}\"");
                    if (!CreateProcessW(cmd, commandLine, IntPtr.Zero, IntPtr.Zero, true,
                            CREATE_NO_WINDOW | EXTENDED_STARTUPINFO_PRESENT, IntPtr.Zero, workingDirectory,
                            ref startup, out process))
                        throw new Win32Exception();
                }
                finally
                {
                    CloseIn(shell, childOut);
                    CloseIn(shell, childNul);
                    writePipe.Dispose();
                    if (attributesReady) DeleteProcThreadAttributeList(attributes);
                    Marshal.FreeHGlobal(attributes);
                    Marshal.FreeHGlobal(parentValue);
                    Marshal.FreeHGlobal(handleValues);
                }

                using var child = new SafeProcessHandle(process.hProcess, true);
                CloseHandle(process.hThread);

                // 読み取りは別タスクで行い、出力でパイプが詰まらないようにする
                var output = Task.Run(() =>
                {
                    using var reader = new StreamReader(new FileStream(readPipe, FileAccess.Read), Encoding.UTF8);
                    return reader.ReadToEnd();
                });

                // 孫プロセスがパイプを掴んだままでも戻れるよう、読み取り完了も時間制限の対象にする
                if (!output.Wait(timeout) || WaitForSingleObject(child, (uint)timeout.TotalMilliseconds) != 0)
                {
                    try { System.Diagnostics.Process.GetProcessById(process.dwProcessId).Kill(entireProcessTree: true); }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
                    throw new TimeoutException($"{Path.GetFileName(exePath)} timed out.");
                }

                if (!GetExitCodeProcess(child, out int exitCode)) throw new Win32Exception();
                return (exitCode, output.Result);
            }
        }

        private static bool IsElevated(SafeProcessHandle process)
        {
            if (!OpenProcessToken(process, TOKEN_QUERY, out SafeAccessTokenHandle token)) throw new Win32Exception();
            using (token)
            {
                if (!GetTokenInformation(token, TokenElevation, out int elevated, sizeof(int), out _)) throw new Win32Exception();
                return elevated != 0;
            }
        }

        private static IntPtr DuplicateInto(SafeProcessHandle target, SafeHandle source)
        {
            if (!DuplicateHandle(GetCurrentProcess(), source.DangerousGetHandle(), target.DangerousGetHandle(),
                    out IntPtr duplicate, 0, true, DUPLICATE_SAME_ACCESS))
                throw new Win32Exception();
            return duplicate;
        }

        private static void CloseIn(SafeProcessHandle target, IntPtr handle)
        {
            if (handle != IntPtr.Zero)
                DuplicateHandle(target.DangerousGetHandle(), handle, IntPtr.Zero, out _, 0, false, DUPLICATE_CLOSE_SOURCE);
        }

        private static void SetAttribute(IntPtr list, int attribute, IntPtr value, int size)
        {
            if (!UpdateProcThreadAttribute(list, 0, attribute, value, size, IntPtr.Zero, IntPtr.Zero))
                throw new Win32Exception();
        }

        private const uint PROCESS_CREATE_PROCESS = 0x0080;
        private const uint PROCESS_DUP_HANDLE = 0x0040;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const uint TOKEN_QUERY = 0x0008;
        private const int TokenElevation = 20;
        private const uint DUPLICATE_CLOSE_SOURCE = 0x1;
        private const uint DUPLICATE_SAME_ACCESS = 0x2;
        private const int PROC_THREAD_ATTRIBUTE_PARENT_PROCESS = 0x00020000;
        private const int PROC_THREAD_ATTRIBUTE_HANDLE_LIST = 0x00020002;
        private const int STARTF_USESTDHANDLES = 0x100;
        private const uint CREATE_NO_WINDOW = 0x08000000;
        private const uint EXTENDED_STARTUPINFO_PRESENT = 0x00080000;

        [StructLayout(LayoutKind.Sequential)]
        private struct STARTUPINFO
        {
            public int cb;
            public IntPtr lpReserved, lpDesktop, lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2;
            public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct STARTUPINFOEX
        {
            public STARTUPINFO StartupInfo;
            public IntPtr lpAttributeList;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_INFORMATION
        {
            public IntPtr hProcess, hThread;
            public int dwProcessId, dwThreadId;
        }

        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll", SetLastError = true)] private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, uint processId);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CreatePipe(out SafeFileHandle read, out SafeFileHandle write, IntPtr attributes, int size);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool DuplicateHandle(IntPtr sourceProcess, IntPtr source, IntPtr targetProcess, out IntPtr target, uint access, bool inherit, uint options);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref IntPtr size);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool UpdateProcThreadAttribute(IntPtr list, uint flags, IntPtr attribute, IntPtr value, IntPtr size, IntPtr previous, IntPtr returnSize);
        [DllImport("kernel32.dll")] private static extern void DeleteProcThreadAttributeList(IntPtr list);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CreateProcessW(string applicationName, StringBuilder commandLine, IntPtr processAttributes, IntPtr threadAttributes,
            bool inheritHandles, uint flags, IntPtr environment, string currentDirectory, ref STARTUPINFOEX startupInfo, out PROCESS_INFORMATION processInformation);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern uint WaitForSingleObject(SafeProcessHandle handle, uint milliseconds);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetExitCodeProcess(SafeProcessHandle process, out int exitCode);
        [DllImport("advapi32.dll", SetLastError = true)] private static extern bool OpenProcessToken(SafeProcessHandle process, uint access, out SafeAccessTokenHandle token);
        [DllImport("advapi32.dll", SetLastError = true)] private static extern bool GetTokenInformation(SafeAccessTokenHandle token, int infoClass, out int info, int length, out int returnLength);
    }
}
