using System;
using System.IO;

namespace Core
{
    /// <summary>
    /// Writes a file so that whoever reads it finds the previous one or the new one, and never
    /// half of either.
    ///
    /// **Written beside the destination and swapped in.** A write that fails half way - a full
    /// disk, a dropped connection, a process that is killed - leaves the destination as it was,
    /// and the half-written file carries a suffix nothing reads. That matters here because what
    /// is left behind is read as though it were whole: a truncated <c>project.json</c> is a map
    /// with holes in it, and a truncated <c>.scl</c> is imported as the block.
    ///
    /// **`File.Replace`, and two moves where it fails.** It swaps the two files in one call, but a
    /// volume may not do it, and another program holding either file stops it too. Then the
    /// previous file is moved aside, never deleted, until the new one has its name - so whatever
    /// fails, one of the two is still there.
    ///
    /// **A temporary name of its own for each write**, so two at once cannot swap in each other's
    /// content. One that a killed write left behind is cleared by a later write to the same file.
    /// </summary>
    public static class SafeFile
    {
        private const string Suffix = ".writing";
        private const string AsideSuffix = ".previous";

        // Far longer than any write here takes: a younger temporary may be another program's.
        private static readonly TimeSpan Abandoned = TimeSpan.FromDays(1);

        /// <summary>
        /// Has <paramref name="fill"/> write the new content to a temporary path beside
        /// <paramref name="path"/>, then puts it in place. **Throws what the write throws**, so a
        /// caller keeps turning failures into its own sentences. The temporary survives only when
        /// it is the one copy left, and then the exception says where it is.
        /// </summary>
        /// <param name="refuseReadOnly">
        /// When true, a destination that exists and is read-only is refused with an
        /// <see cref="UnauthorizedAccessException"/> before anything is written, as
        /// <c>File.WriteAllText</c> would. By default a read-only destination is replaced.
        /// </param>
        public static void Write(string path, Action<string> fill, bool refuseReadOnly = false)
        {
            if (refuseReadOnly && File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0)
            {
                throw new UnauthorizedAccessException("Access to the path '" + path + "' is denied.");
            }

            string temporary = path + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + Suffix;
            bool filled = false;

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                fill(temporary);

                filled = true;
                Swap(temporary, path, refuseReadOnly);

                temporary = null;
                ClearAbandoned(path);
            }
            catch (Exception exception) when (filled && !File.Exists(path) && File.Exists(temporary))
            {
                string left = temporary;
                temporary = null;

                throw new IOException(exception.Message + " The new content is at " + left + ".", exception);
            }
            finally
            {
                Discard(temporary);
            }
        }

        /// <summary>Writes <paramref name="content"/> to <paramref name="path"/>.</summary>
        internal static void WriteBytes(string path, byte[] content) =>
            Write(path, temporary => File.WriteAllBytes(temporary, content));

        /// <summary>
        /// Copies <paramref name="from"/> to <paramref name="path"/>. The copy is made writable:
        /// off a read-only checkout it arrives read-only, and then neither the next write nor a
        /// clean-up could replace or remove it.
        /// </summary>
        internal static void Copy(string from, string path) =>
            Write(path, temporary =>
            {
                File.Copy(from, temporary, true);
                File.SetAttributes(temporary, FileAttributes.Normal);
            });

        private static void Swap(string temporary, string path, bool refuseReadOnly)
        {
            if (!File.Exists(path))
            {
                File.Move(temporary, path);
                return;
            }

            // A read-only destination refuses Replace as surely as it refuses Delete. When it is
            // to be refused, the attribute is left alone, so one set while the temporary was being
            // written is refused by Windows rather than cleared here.
            if (!refuseReadOnly) File.SetAttributes(path, FileAttributes.Normal);

            try
            {
                File.Replace(temporary, path, null, true);
            }
            catch (Exception exception) when (exception is IOException || exception is PlatformNotSupportedException)
            {
                // Only while the new content is still whole under its temporary name; if Replace
                // got far enough to take it, what it says is the answer.
                if (!File.Exists(temporary)) throw;

                MoveIn(temporary, path);
            }
        }

        /// <summary>The same swap in two moves. When the second fails, the first is undone.</summary>
        private static void MoveIn(string temporary, string path)
        {
            // Replace can fail with the previous file already gone.
            string aside = File.Exists(path) ? temporary + AsideSuffix : null;

            if (aside != null) File.Move(path, aside);

            try
            {
                File.Move(temporary, path);
            }
            catch (Exception)
            {
                if (aside != null) File.Move(aside, path);
                throw;
            }

            Discard(aside);
        }

        /// <summary>
        /// Only once the destination is written: until then, one of these may be the only copy.
        /// </summary>
        private static void ClearAbandoned(string path)
        {
            try
            {
                string[] left = Directory.GetFiles(
                    Path.GetDirectoryName(path), Path.GetFileName(path) + ".*" + Suffix);

                foreach (string one in left)
                    if (DateTime.UtcNow - File.GetLastWriteTimeUtc(one) > Abandoned) Discard(one);
            }
            catch (Exception)
            {
                // Only tidying, and the write is already done.
            }
        }

        private static void Discard(string temporary)
        {
            try
            {
                if (temporary != null && File.Exists(temporary)) File.Delete(temporary);
            }
            catch (Exception)
            {
                // It carries a suffix nothing reads.
            }
        }
    }
}
