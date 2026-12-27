using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

using Microsoft.Win32;

namespace Openness.Shared
{
    /// <summary>
    /// Finds the TIA Openness assemblies at run time, so an executable can load them.
    ///
    /// **An Openness client has to do this and an Add-In never does.** Inside TIA the
    /// assemblies are already in the process; out here they are not in the GAC, not beside the
    /// executable - projects reference them with `Private=False` because redistributing them is
    /// not allowed - and only the installation knows where they are.
    ///
    /// **One copy for every TIA version.** Nothing here touches a Siemens type: the version is
    /// what the executable says it was built against, handed in by <see cref="Install"/>.
    ///
    /// **The registry publishes V20 whole and V21 by half**, which is the shape of this class. Read
    /// off a real station, where three are installed:
    ///
    /// <code>
    /// HKLM\SOFTWARE\Siemens\Automation\Openness         has: 20.0, 21.0, 21.1, AllowList
    ///     20.0\PublicAPI\20.0.0.0   PublicKeyToken, Siemens.Engineering, Siemens.Engineering.Hmi,
    ///                               AssemblyVersion, EngineeringVersion
    ///     20.0\PublicAPI\17.0.0.0   the same, for each older API it still serves
    ///     21.0\PublicAPI\21.0.0.0   a path for Siemens.Engineering.Base, and for no other
    ///     21.1\PublicAPI\21.1.0.0   the same
    ///     21.1\PublicAPI\21.0.0.0   the same, for a copy of V21's API that V21.1 brings
    /// </code>
    ///
    /// So V20 resolves by name, and from V21 on `Siemens.Engineering.Step7` has to be derived. What
    /// a published path gives is the *layout* - `...\Portal V20\PublicAPI\V20\` - and that
    /// transfers: the same installation root, with the version segments rewritten, is where this
    /// version's assemblies are. The root comes from the machine, not from a hardcoded
    /// `C:\Program Files`.
    ///
    /// **A file is asked its version before it is loaded** (<see cref="ApiVersion.Accepts"/>),
    /// unless somebody put it beside the executable: V21 and V21.1 share names and public key
    /// token, so nothing else would stop the wrong one.
    ///
    /// **It is installed before anything Siemens is touched**, and the caller keeps that true by
    /// putting the first such use behind a method the JIT has not reached yet. Resolving runs
    /// once per assembly; the CLR caches what a handler returns.
    /// </summary>
    public static class OpennessAssemblies
    {
        private const string Root = @"SOFTWARE\Siemens\Automation\Openness";

        /// <summary>
        /// V21 ships its sixteen assemblies under a framework subfolder, which V20 does not have.
        /// Probed after the folder itself, so a layout without it still works.
        /// </summary>
        private static readonly string[] Subfolders = { "", "net48" };

        /// <summary>Enough of an account to act on. The window scrolls, so it can be generous.</summary>
        private const int MostLines = 60;

        private static readonly List<string> Looked = new List<string>();
        private static readonly object Gate = new object();

        /// <summary>The version the executable was built against, once installed.</summary>
        private static ApiVersion _built;

        /// <summary>
        /// Starts resolving Siemens assemblies for one TIA version. **Once per process**: a
        /// second call is ignored, whatever version it names, since a process holds one version's
        /// assemblies or the other's and never both.
        /// </summary>
        /// <param name="version">
        /// As the registry spells it: <c>20.0</c> for the V17-V20 build, <c>21.0</c> for V21,
        /// <c>21.1</c> for V21.1. On a station with several installed, only that version's
        /// assemblies are taken.
        /// </param>
        public static void Install(string version)
        {
            ApiVersion built = ApiVersion.Parse(version);

            lock (Gate)
            {
                if (_built != null) return;

                _built = built;
            }

            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
        }

        /// <summary>
        /// Where this looked, for the window to show when a load failed - or null when nothing
        /// was looked for.
        ///
        /// **Because the alternative is another round trip to the VM**: this is what turned "V21
        /// does not work" into the layout above in one run.
        /// </summary>
        public static string Report()
        {
            lock (Looked)
            {
                if (Looked.Count == 0) return null;

                return "Where the Openness assemblies were looked for:" + Environment.NewLine +
                       "    " + string.Join(Environment.NewLine + "    ", Looked.ToArray());
            }
        }

        private static void Note(string line)
        {
            lock (Looked)
            {
                if (Looked.Count >= MostLines) return;

                Looked.Add(Looked.Count == MostLines - 1 ? "…and more" : line);
            }
        }

        private static Assembly Resolve(object sender, ResolveEventArgs args)
        {
            string wanted = new AssemblyName(args.Name).Name;

            // Only ever Siemens': anything else missing is our own packaging problem, and
            // answering null leaves the CLR's own message intact.
            if (!wanted.StartsWith("Siemens.", StringComparison.OrdinalIgnoreCase)) return null;

            string path = Find(wanted);

            if (path == null)
            {
                Note(wanted + ": NOT FOUND");
                return null;
            }

            Note(wanted + " -> " + path);

            return Assembly.LoadFrom(path);
        }

        private static string Find(string assembly)
        {
            // Beside the executable first: that is where a station with an unusual
            // installation can be helped by hand, and where a test can put a stand-in. Whoever put
            // a file there chose it, so its version is not questioned.
            string beside = Beside(assembly);
            if (beside != null) return beside;

            List<string> published = new List<string>();

            string named = InRegistry(assembly, published);
            if (named != null) return named;

            // Nothing published this assembly by name. Every folder the registry does mention is
            // a place its siblings live, and the layout those folders reveal says where this
            // version's own are.
            return Probe(Folders(published), assembly);
        }

        /// <summary>
        /// Walks the Openness key for an entry naming this assembly, collecting every path it
        /// publishes on the way - which is what the fallback needs whether this succeeds or not.
        /// </summary>
        private static string InRegistry(string assembly, List<string> published)
        {
            try
            {
                using (RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey root = machine.OpenSubKey(Root))
                {
                    if (root == null)
                    {
                        Note(@"HKLM\" + Root + " does not exist");
                        return null;
                    }

                    string[] versions = root.GetSubKeyNames();
                    Note(@"HKLM\" + Root + " has: " + string.Join(", ", versions));

                    // This version first; the others only so their paths reach `published`.
                    string found = InVersion(root, _built.Registry, assembly, published);
                    if (found != null) return found;

                    foreach (string version in versions)
                    {
                        if (string.Equals(version, _built.Registry, StringComparison.OrdinalIgnoreCase)) continue;

                        InVersion(root, version, assembly, published);
                    }

                    return null;
                }
            }
            catch (Exception exception)
            {
                // A locked-down machine can refuse the read outright. There is nothing to do
                // about it here; the caller turns a failed load into a sentence on screen.
                Note("the registry could not be read: " + exception.Message);
                return null;
            }
        }

        private static string InVersion(RegistryKey root, string version, string assembly, List<string> published)
        {
            using (RegistryKey api = root.OpenSubKey(version + @"\PublicAPI"))
            {
                if (api == null) return null;

                string found = null;

                foreach (string name in Ordered(api.GetSubKeyNames(), version))
                {
                    using (RegistryKey entries = api.OpenSubKey(name))
                    {
                        if (entries == null) continue;

                        string[] values = entries.GetValueNames();
                        Note(version + @"\PublicAPI\" + name + " publishes: " + string.Join(", ", values));

                        foreach (string value in values)
                        {
                            string path = entries.GetValue(value) as string;
                            if (string.IsNullOrWhiteSpace(path)) continue;

                            if (!published.Contains(path)) published.Add(path);

                            // Loosely matched: a value is named either by the simple name or by
                            // the full display name, and which one an installation writes is not
                            // something to bet a launch on.
                            bool names = string.Equals(value, assembly, StringComparison.OrdinalIgnoreCase) ||
                                         value.StartsWith(assembly + ",", StringComparison.OrdinalIgnoreCase);

                            if (found == null && names && File.Exists(path) && Accepted(path)) found = path;
                        }
                    }
                }

                return found;
            }
        }

        /// <summary>
        /// The API subkeys, this version's first and the rest newest-first.
        ///
        /// **Order is the whole of it, and taking them as they came was a real bug.** One TIA
        /// installation serves every older API it is compatible with, so `20.0\PublicAPI\` holds
        /// `17.0.0.0`, `18.0.0.0`, `19.0.0.0` *and* `20.0.0.0`, each publishing its own
        /// `Siemens.Engineering`. Enumerated as the registry returns them, the first match is
        /// **V17** - which loaded, and then failed on the first type V17 does not have:
        /// *"Could not load type 'Siemens.Engineering.SW.Units.PlcUnitBase' from assembly
        /// 'Siemens.Engineering, Version=17.0.0.0'"*. Software units did not exist yet.
        /// </summary>
        private static IEnumerable<string> Ordered(string[] names, string version)
        {
            List<string> rest = new List<string>(names);
            List<string> ordered = new List<string>();

            foreach (string name in names)
            {
                if (!name.StartsWith(version + ".", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(name, version, StringComparison.OrdinalIgnoreCase)) continue;

                ordered.Add(name);
                rest.Remove(name);
            }

            // Newest first among the rest: an older API is a fallback, and the newest of them is
            // the one most likely to carry what this was compiled against.
            rest.Sort((left, right) => Comparable(right).CompareTo(Comparable(left)));
            ordered.AddRange(rest);

            return ordered;
        }

        private static System.Version Comparable(string name)
        {
            System.Version parsed;

            return System.Version.TryParse(name, out parsed) ? parsed : new System.Version(0, 0);
        }

        /// <summary>
        /// Every folder worth probing: this version's own first - under every installation root the
        /// registry's paths reveal, then under the ordinary one - and after them the folders the
        /// registry names, which may be another version's.
        /// </summary>
        private static List<string> Folders(List<string> published)
        {
            List<string> named = new List<string>();
            foreach (string path in published) Add(named, Containing(path));

            List<string> folders = new List<string>();
            foreach (string folder in named) AddOwn(folders, InstallationRoot(folder));

            foreach (string programFiles in new[]
                     {
                         Environment.GetEnvironmentVariable("ProgramW6432"),
                         Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)
                     })
            {
                if (string.IsNullOrWhiteSpace(programFiles)) continue;

                AddOwn(folders, Path.Combine(programFiles, "Siemens", "Automation"));
            }

            foreach (string folder in named) Add(folders, folder);

            return folders;
        }

        /// <summary>
        /// Where an installation root keeps this version's API. `PublicAPI\V20\` is what the
        /// layout implies; `PublicAPI\` itself is there because an installation may not repeat the
        /// segment, and a probe costs a file-exists call.
        /// </summary>
        private static void AddOwn(List<string> folders, string root)
        {
            if (root == null) return;

            string api = Path.Combine(root, "Portal " + _built.Segment, "PublicAPI");

            Add(folders, Path.Combine(api, _built.Segment));
            Add(folders, api);
        }

        /// <summary>
        /// What sits above a <c>Portal Vxx</c> folder - the installation root every version
        /// shares, taken out of a path the registry published. A station that installed TIA on
        /// D:, or under a renamed folder, still resolves.
        /// </summary>
        private static string InstallationRoot(string folder)
        {
            if (folder == null) return null;

            int portal = folder.IndexOf(@"\Portal V", StringComparison.OrdinalIgnoreCase);

            return portal < 0 ? null : folder.Substring(0, portal);
        }

        private static string Containing(string path)
        {
            try
            {
                return Directory.Exists(path) ? path : Path.GetDirectoryName(path);
            }
            catch (Exception)
            {
                // A value that is not a path at all.
                return null;
            }
        }

        private static void Add(List<string> folders, string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return;

            foreach (string known in folders)
                if (string.Equals(known, folder, StringComparison.OrdinalIgnoreCase)) return;

            folders.Add(folder);
        }

        private static string Probe(List<string> folders, string assembly)
        {
            foreach (string folder in folders)
            {
                foreach (string subfolder in Subfolders)
                {
                    string path = subfolder.Length == 0
                        ? Path.Combine(folder, assembly + ".dll")
                        : Path.Combine(folder, subfolder, assembly + ".dll");

                    bool there = File.Exists(path);
                    Note((there ? "found   " : "probed  ") + path);

                    if (there && Accepted(path)) return path;
                }
            }

            return null;
        }

        /// <summary>
        /// Whether a file found is an assembly this build can use, read without loading it. One
        /// that is not is written down, so the report says why it was passed over.
        /// </summary>
        private static bool Accepted(string path)
        {
            try
            {
                System.Version found = AssemblyName.GetAssemblyName(path).Version;
                if (_built.Accepts(found)) return true;

                Note("passed over " + path + ": it is " + found + ", not " + _built.Registry);
            }
            catch (Exception exception)
            {
                Note("passed over " + path + ": " + exception.Message);
            }

            return false;
        }

        /// <summary>
        /// The executable's own folder. **Its base directory, not this assembly's location** - the
        /// two are the same folder once built, but the question is where the executable is.
        /// </summary>
        private static string Beside(string assembly)
        {
            try
            {
                string folder = AppDomain.CurrentDomain.BaseDirectory;

                if (string.IsNullOrEmpty(folder)) return null;

                string path = Path.Combine(folder, assembly + ".dll");

                return File.Exists(path) ? path : null;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
