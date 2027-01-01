using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace GameShow
{
    internal sealed class GameSession
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Startup { public int cb; public string reserved, desktop, title; public int x,y,cx,cy,charsX,charsY,fill,flags; public short show,reservedSize; public IntPtr reservedPtr,input,output,error; }
        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessInfo { public IntPtr process,thread; public int pid,tid; }
        [StructLayout(LayoutKind.Sequential)]
        private struct Accounting { public long user,kernel,periodUser,periodKernel; public uint faults,total,active,terminated; }
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] private static extern IntPtr CreateJobObject(IntPtr attr,string name);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] private static extern bool CreateProcess(string app,StringBuilder command,IntPtr pa,IntPtr ta,bool inherit,uint flags,IntPtr env,string directory,ref Startup startup,out ProcessInfo process);
        [DllImport("kernel32.dll", SetLastError=true)] private static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
        [DllImport("kernel32.dll", SetLastError=true)] private static extern bool QueryInformationJobObject(IntPtr job,int type,out Accounting info,int size,IntPtr length);
        [DllImport("kernel32.dll", SetLastError=true)] private static extern uint ResumeThread(IntPtr thread);
        [DllImport("kernel32.dll")] private static extern uint WaitForSingleObject(IntPtr handle,uint timeout);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);

        internal string Run(ProcessStartInfo spec,TimeSpan timeout)
        {
            IntPtr job=CreateJobObject(IntPtr.Zero,null);
            if(job==IntPtr.Zero) throw new Win32Exception();
            ProcessInfo process=new ProcessInfo();
            try
            {
                var startup=new Startup(); startup.cb=Marshal.SizeOf(startup);
                if(!CreateProcess(spec.FileName,new StringBuilder("\""+spec.FileName+"\" "+spec.Arguments),IntPtr.Zero,IntPtr.Zero,false,4,IntPtr.Zero,spec.WorkingDirectory,ref startup,out process)) throw new Win32Exception();
                // No kill-on-close flag: timeouts and closing GameShow leave games running.
                bool tracked=AssignProcessToJobObject(job,process.process);
                if(ResumeThread(process.thread)==uint.MaxValue) throw new Win32Exception();
                var watch=Stopwatch.StartNew();
                while(watch.Elapsed<timeout)
                {
                    bool running;
                    if(tracked)
                    {
                        Accounting info;
                        if(!QueryInformationJobObject(job,1,out info,Marshal.SizeOf(typeof(Accounting)),IntPtr.Zero))
                            return "No se pudo seguir la sesión; los procesos continúan sin intervención.";
                        running=info.active>0;
                    }
                    else running=WaitForSingleObject(process.process,0)==258;
                    if(!running) return !tracked ? "Terminó el proceso inicial; Windows no permitió seguir sus hijos." :
                        watch.Elapsed.TotalSeconds<2 ? "Salida temprana: revisa el juego o emulador." : "Sesión finalizada.";
                    Thread.Sleep(50);
                }
                return "Tiempo de seguimiento agotado. El juego puede seguir abierto; no se terminó ningún proceso.";
            }
            finally
            {
                if(process.thread!=IntPtr.Zero) CloseHandle(process.thread);
                if(process.process!=IntPtr.Zero) CloseHandle(process.process);
                CloseHandle(job);
            }
        }
    }
}
