using System;
using System.Diagnostics;
using System.Reflection;
using System.IO;
using System.Threading;
internal static class ProcessFixture
{
    private static void Main(string[] args)
    {
        if(args.Length==1 && args[0]=="parent")
            Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"child") { UseShellExecute=false });
        else
        {
            Thread.Sleep(args.Length==1 && args[0]=="child"?2400:400);
            if(args.Length==1 && args[0]=="timeout") File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-completed.tmp"),"completed naturally");
        }
    }
}
