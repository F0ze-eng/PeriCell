using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace PeriCell
{
    // Only load the bundled, known BCL dependencies of the portable protocol code.
    // The desktop app does not need a separate .NET SDK, NuGet restore or installer.
    internal static class RuntimeFiles
    {
        static readonly Dictionary<string,Assembly> Loaded = new Dictionary<string,Assembly>(StringComparer.Ordinal);
        [ModuleInitializer]
        internal static void Register() { AppDomain.CurrentDomain.AssemblyResolve += Resolve; }

        static Assembly Resolve(object sender,ResolveEventArgs e)
        {
            string name = new AssemblyName(e.Name).Name;
            switch(name) {
                case "System.Memory":
                case "System.Buffers":
                case "System.Numerics.Vectors":
                case "System.Runtime.CompilerServices.Unsafe": break;
                default: return null;
            }
            lock(Loaded) {
                if(Loaded.TryGetValue(name,out Assembly known)) return known;
                using(Stream stream=typeof(RuntimeFiles).Assembly.GetManifestResourceStream("PeriCell.Bcl."+name+".dll")) {
                    if(stream==null) return null;
                    var bytes=new byte[checked((int)stream.Length)];
                    int offset=0;
                    while(offset<bytes.Length) {
                        int read=stream.Read(bytes,offset,bytes.Length-offset);
                        if(read<=0)throw new EndOfStreamException();
                        offset+=read;
                    }
                    Assembly dll=Assembly.Load(bytes);
                    if(dll.GetName().Name!=name) throw new FileLoadException(name);
                    Loaded[name]=dll;
                    return dll;
                }
            }
        }
    }
}
