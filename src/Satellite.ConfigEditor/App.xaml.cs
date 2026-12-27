using System;
using System.IO;
using System.Windows;

using Core.Logging;

using Satellite.ConfigEditor.Document;
using Satellite.ConfigEditor.Handoff;

using UI.Shared;

namespace Satellite.ConfigEditor
{
    public partial class App : Application
    {
        /// <summary>
        /// Opened first, so the handoff and a window that gives way to another are recorded
        /// too - and closed last, so its closing line counts everything the run said.
        /// </summary>
        private readonly Log _log = Log.For(LogPaths.ConfigEditor);

        /// <summary>The claim this editor holds, so choosing the same project again is not a refusal.</summary>
        private static string _claimed;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // What escapes every handler, with its stack, before WPF reports it. Not handled
            // here: recording a crash is not a reason to pretend it did not happen.
            DispatcherUnhandledException += (sender, args) => _log.Failed("unhandled", args.Exception);

            EditorRequest request = HandoffReader.Read(e.Args);

            _log.Info("started - project " + Said(request.ProjectName) + ", folder " + Said(request.ProjectDirectory));

            if (request.Problem != null) _log.Warn(request.Problem);

            // The same resolution the window uses - see ConfigLocation - so two windows over one
            // file cannot each conclude they are alone.
            if (!Claim(ConfigLocation.Resolve(request.ProjectDirectory), _log))
            {
                _log.Info("another editor already has this, so this one gave way");
                Shutdown();
                return;
            }

            // No StartupUri in App.xaml: leaving it there makes WPF create a second window
            // once this returns, which looks exactly like a broken guard and is not.
            new MainWindow(request, _log).Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _log.Dispose();

            base.OnExit(e);
        }

        /// <summary>
        /// One editor per config.json, whoever starts it: two windows over one file lose each
        /// other's changes in silence. Asked on starting and again by the window for a project
        /// chosen there, which lets go of the one before. The path is made absolute, so
        /// letter case, a "." segment or a short name make no second claim. A junction, a mapped
        /// drive and a UNC path to the same file still do.
        /// </summary>
        /// <returns>False when another editor has that file.</returns>
        internal static bool Claim(string configPath, Log log)
        {
            string claim = "ConfigEditor.file-" + SingleInstance.PathKey(Absolute(configPath, log));

            if (claim == _claimed) return true;
            if (!SingleInstance.Claim(claim)) return false;

            _claimed = claim;
            return true;
        }

        /// <summary>
        /// <paramref name="path"/> made absolute, its "." and ".." segments gone. As written when
        /// Windows will not take it - the window then says why - and blank when there is none.
        /// </summary>
        private static string Absolute(string path, Log log)
        {
            if (string.IsNullOrWhiteSpace(path)) return path;

            try
            {
                return Path.GetFullPath(path);
            }
            catch (Exception exception)
            {
                log.Warn("the configuration path could not be made absolute, so the guard keys on it as written - " +
                          exception.Message);
                return path;
            }
        }

        /// <summary>An argument as the log should carry it, blank and absent reading alike.</summary>
        private static string Said(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "(none)" : value;
        }
    }
}
