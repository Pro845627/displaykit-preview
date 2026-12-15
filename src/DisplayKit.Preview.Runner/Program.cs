using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace DisplayKit.Preview.Runner
{
    public static class Program
    {
        private static readonly List<string> ProbeDirs = new List<string>();

        public static int Main(string[] args)
        {
            // The real DisplayKit assembly is not copied next to the runner. Install the
            // resolver before JITting any method that mentions DisplayKit/Preview types.
            ProbeDirs.Add(AppContext.BaseDirectory);

            // Allow a runtime override without rebuilding the host.
            string envManaged = Environment.GetEnvironmentVariable("SCPSL_MANAGED");
            if (string.IsNullOrEmpty(envManaged))
                envManaged = Environment.GetEnvironmentVariable("ScpslManaged");
            if (!string.IsNullOrEmpty(envManaged))
                ProbeDirs.Add(envManaged);

            foreach (AssemblyMetadataAttribute meta in typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
            {
                if (meta.Key == "ProbeDir" && !string.IsNullOrEmpty(meta.Value))
                    ProbeDirs.Add(meta.Value);
            }

            // The scenario assembly's directory contains its dependency probing targets too.
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--assembly" && i + 1 < args.Length)
                    ProbeDirs.Add(Path.GetDirectoryName(Path.GetFullPath(args[i + 1])));
            }

            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
            return Run(args);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int Run(string[] args)
        {
            return DisplayKit.Preview.PreviewRunner.Main(args);
        }

        private static Assembly Resolve(object sender, ResolveEventArgs args)
        {
            string fileName = new AssemblyName(args.Name).Name + ".dll";
            if (fileName == "Northwood.SCPSL.dll")
            {
                // Prefer the DLL the user placed at the workspace root over the copy in the game.
                foreach (string dir in ProbeDirs)
                {
                    if (!dir.EndsWith("SCPSL_Data\\Managed", StringComparison.OrdinalIgnoreCase) &&
                        !dir.EndsWith("SCPSL_Data/Managed", StringComparison.OrdinalIgnoreCase))
                    {
                        string preferred = Path.Combine(dir, fileName);
                        if (File.Exists(preferred))
                            return Assembly.LoadFrom(preferred);
                    }
                }
            }

            foreach (string dir in ProbeDirs)
            {
                if (string.IsNullOrEmpty(dir)) continue;
                string path = Path.Combine(dir, fileName);
                if (File.Exists(path))
                    return Assembly.LoadFrom(path);
            }
            return null;
        }
    }
}
