using System;
using System.ComponentModel;
using System.Linq;

namespace Satellite.ConfigEditor
{
    /// <summary>
    /// One entry in the left-hand navigation, and which part of the document it answers
    /// for - which is how a problem lands a dot next to the section that owns it.
    /// </summary>
    public sealed class Section : INotifyPropertyChanged
    {
        private bool _hasIssues;

        public Section(string name, params string[] prefixes)
        {
            Name = name;
            Prefixes = prefixes;
        }

        public string Name { get; }

        public string[] Prefixes { get; }

        /// <summary>False while a section is still edited by hand rather than here.</summary>
        public bool Editable { get; set; } = true;

        public bool HasIssues
        {
            get => _hasIssues;
            set
            {
                if (_hasIssues == value) return;

                _hasIssues = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasIssues)));
            }
        }

        public bool Owns(string path) =>
            Prefixes.Any(prefix =>
                path != null &&
                (path.Equals(prefix, StringComparison.Ordinal) ||
                 path.StartsWith(prefix + ".", StringComparison.Ordinal) ||
                 path.StartsWith(prefix + "[", StringComparison.Ordinal)));

        public override string ToString() => Name;

        public event PropertyChangedEventHandler PropertyChanged;
    }
}
