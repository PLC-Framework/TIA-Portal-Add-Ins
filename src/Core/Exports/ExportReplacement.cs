using System;
using System.Collections.Generic;
using System.IO;

namespace Core.Exports
{
    /// <summary>
    /// Writes an export over the one before it, which is given up only once the new one is there.
    ///
    /// **Openness will not write onto a file that exists**, so the previous copy has to leave its
    /// name first. It is moved aside rather than deleted: TIA refuses a block that is not
    /// consistent, and that copy may be the last good one there is.
    /// </summary>
    public static class ExportReplacement
    {
        /// <summary>
        /// What the previous copy is called while the new one is written. One left by a run that
        /// was cut short is the last copy known to be whole, so the next export starts from it.
        /// </summary>
        public const string AsideSuffix = "~";

        /// <summary>
        /// Runs <paramref name="write"/> with every one of <paramref name="paths"/> free. When it
        /// answers false or throws, each path is left as it was before: the previous copy back
        /// under its name, or nothing where there was none. **Throws what the write throws.**
        /// </summary>
        /// <param name="paths">
        /// The files one write produces, which are kept or replaced together; the first is the one
        /// every write has. Its copy aside is the first to go when a write is done and the last to
        /// go back when it is not, so **as long as it is there, the copies aside are the good ones**.
        /// </param>
        public static void Write(Func<bool> write, params string[] paths)
        {
            List<string> freed = new List<string>();
            bool written;

            try
            {
                Settle(paths);

                foreach (string path in paths)
                {
                    SetAside(path);
                    freed.Add(path);
                }

                written = write();
            }
            catch (Exception exception)
            {
                string lost = PutBack(freed);
                if (lost == null) throw;

                throw new IOException(exception.Message + " " + lost, exception);
            }

            if (written)
            {
                foreach (string path in freed) File.Delete(path + AsideSuffix);
                return;
            }

            string kept = PutBack(freed);
            if (kept != null) throw new IOException(kept);
        }

        /// <summary>
        /// Finishes a run cut short after its write was done: the first copy aside is gone, so the
        /// others are older than what is under the real names.
        /// </summary>
        private static void Settle(string[] paths)
        {
            if (File.Exists(paths[0] + AsideSuffix) || !File.Exists(paths[0])) return;

            foreach (string path in paths) File.Delete(path + AsideSuffix);
        }

        private static void SetAside(string path)
        {
            if (!File.Exists(path)) return;

            // Moving a read-only file works where deleting it is refused, so it is refused here,
            // before anything is written.
            if ((File.GetAttributes(path) & FileAttributes.ReadOnly) != 0)
                throw new UnauthorizedAccessException("Access to the path '" + path + "' is denied.");

            // Both there: the run before was cut short, and what is under the real name may be half
            // a file.
            if (File.Exists(path + AsideSuffix)) File.Delete(path);
            else File.Move(path, path + AsideSuffix);
        }

        /// <returns>Null, or what could not go back and where it is.</returns>
        private static string PutBack(List<string> freed)
        {
            for (int i = freed.Count - 1; i >= 0; i--)
            {
                string aside = freed[i] + AsideSuffix;

                try
                {
                    // Whatever a failed write left is not an export.
                    File.Delete(freed[i]);

                    if (File.Exists(aside)) File.Move(aside, freed[i]);
                }
                catch (Exception exception)
                {
                    // The rest stay aside too, for the next export to take them all.
                    return (File.Exists(aside)
                        ? "The previous copy is at " + aside + ": "
                        : "An incomplete file is left at " + freed[i] + ": ") + exception.Message;
                }
            }

            return null;
        }
    }
}
