using System;
using System.IO;
using System.Linq;
using System.Text;

using Core;
using Core.Config;
using Core.Config.Validation;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Satellite.ConfigEditor.Document
{
    /// <summary>
    /// One config.json, open for editing.
    ///
    /// **The JSON tree is the document, not a model bound to a form.** Editing the tree in
    /// place is what lets a key the model has never heard of survive a save - and this file
    /// is meant to be hand-edited, so somebody's extra key is not a bug to clean up.
    ///
    /// What is preserved: every key, and the order they appear in. What is **not**: the
    /// original whitespace. The file in .example writes <c>"version" : "v2.0"</c> with a
    /// space before the colon, and after a save it reads <c>"version": "v2.0"</c>. Keeping
    /// that would take editing the text by character offsets, which buys tidiness at the
    /// cost of every edit being able to corrupt the file.
    /// </summary>
    public sealed class ConfigDocument
    {
        private readonly JObject _root;
        private string _saved;

        private ConfigDocument(JObject root, string path)
        {
            _root = root;
            Path = path;
            _saved = Serialise();
        }

        /// <summary>Where it lives, or will live. Null only if nothing was chosen.</summary>
        public string Path { get; }

        /// <summary>True when there is something to save.</summary>
        public bool IsDirty => !string.Equals(_saved, Serialise(), StringComparison.Ordinal);

        /// <summary>Opens an existing file.</summary>
        public static ConfigDocument Load(string path, out string error)
        {
            error = null;

            try
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                {
                    error = "There is no file at " + (path ?? "(no path)") + ".";
                    return null;
                }

                string text = File.ReadAllText(path);

                if (string.IsNullOrWhiteSpace(text))
                {
                    error = "The file is empty.";
                    return null;
                }

                JObject root = JObject.Parse(text);

                error = VersionProblem(root, path) ?? DocumentShape.Problem(root);
                return error == null ? new ConfigDocument(root, path) : null;
            }
            catch (JsonReaderException exception)
            {
                // Worth its own message: this one names a line and a column, which is
                // exactly what somebody who broke it by hand needs.
                error = "That is not valid JSON. " + exception.Message;
                return null;
            }
            catch (Exception exception)
            {
                error = "The file could not be read: " + exception.Message;
                return null;
            }
        }

        /// <summary>
        /// A brand new configuration, from the template the operator chose. Nothing is
        /// written until the operator saves - so backing out of a mistake costs nothing.
        /// </summary>
        public static ConfigDocument FromTemplate(string path, TemplateSource source, out string note)
        {
            JObject template = ConfigTemplate.Load(source, out note);
            if (template == null) return null;

            string problem = VersionProblem(template, ConfigTemplate.Path);

            if (problem == null)
            {
                string shape = DocumentShape.Problem(template);
                if (shape == null) return new ConfigDocument(template, path);

                problem = "'" + ConfigTemplate.Path + "' cannot be used: " + shape;
            }

            // Only the user template can be of another version or shape, and only by hand can it
            // go: it may hold something worth copying first.
            note = problem + " Delete it, and creating from the system template leaves a new copy there.";
            return null;
        }

        /// <summary>
        /// Core's answer on the version, asked of the tree. A file of another version is not
        /// opened at all: every field it shares with this one is somewhere else in it, so the
        /// form would show it as empty and the next save would write that.
        /// </summary>
        private static string VersionProblem(JObject root, string path)
        {
            JToken version = root["version"];
            return ConfigLoader.VersionProblem(version is JValue plain ? plain.Value : version, path);
        }

        /// <summary>
        /// A value by document path: <c>metadata.author</c>. Null when any step of the
        /// path is missing, which the caller reads as "not set".
        /// </summary>
        public string Get(string path)
        {
            JToken token = _root.SelectToken(path);
            return token == null || token.Type == JTokenType.Null ? null : token.Value<string>();
        }

        /// <summary>
        /// Sets a value by document path, creating the objects on the way if they are not
        /// there. An empty value **removes** the key rather than writing "": a key present
        /// with nothing in it says no more than an absent one, and the validator treats
        /// them the same, so leaving both possible would only produce files that differ
        /// without meaning anything different.
        ///
        /// **Removing never creates.** The form writes every field back on each change, so
        /// creating the parents of an empty value would plant an empty section in a file that
        /// had none.
        /// </summary>
        public void Set(string path, string value)
        {
            bool removing = string.IsNullOrEmpty(value);

            JObject parent = ParentOf(path, create: !removing);
            if (parent == null) return;

            string leaf = Leaf(path);

            if (removing) parent.Remove(leaf);
            else parent[leaf] = value;
        }

        // The order the root is written in, for a section that was not in the file.
        private static readonly string[] RootOrder = { "version", "metadata", "coreRepo", "templateRepo" };

        /// <summary>
        /// Puts a repository section in the document, or takes it out when it is null. The
        /// object itself goes in, not a copy, so later edits to it are edits to the document.
        /// </summary>
        public void SetSection(string key, JObject section)
        {
            JProperty present = _root.Property(key);

            if (section == null)
            {
                if (present == null) return;

                // Emptied first: an object still inside a removed property counts as owned, and
                // putting it back would insert a copy the form knows nothing about.
                present.Value = JValue.CreateNull();
                present.Remove();
                return;
            }

            if (present != null)
            {
                if (!ReferenceEquals(present.Value, section)) present.Value = section;
                return;
            }

            JProperty previous = RootOrder.TakeWhile(name => name != key).Reverse()
                .Select(name => _root.Property(name)).FirstOrDefault(property => property != null);

            if (previous == null) _root.AddFirst(new JProperty(key, section));
            else previous.AddAfterSelf(new JProperty(key, section));
        }

        private JObject ParentOf(string path, bool create)
        {
            string[] steps = path.Split('.');
            JObject parent = _root;

            for (int i = 0; i < steps.Length - 1; i++)
            {
                JObject next = parent[steps[i]] as JObject;

                if (next == null)
                {
                    if (!create) return null;

                    next = new JObject();
                    parent[steps[i]] = next;
                }

                parent = next;
            }

            return parent;
        }

        private static string Leaf(string path)
        {
            string[] steps = path.Split('.');
            return steps[steps.Length - 1];
        }

        /// <summary>True when the section exists at all.</summary>
        public bool Has(string path) => _root.SelectToken(path) != null;

        /// <summary>
        /// A list inside the document, created on the way if asked for.
        ///
        /// The tree is handed out rather than copied into a model and back: that is what
        /// keeps a save from disturbing anything the editor did not touch, and it is why
        /// this returns the live <see cref="JArray"/> instead of a snapshot.
        /// </summary>
        public JArray ArrayAt(string path, bool create = false)
        {
            JToken token = _root.SelectToken(path);
            if (token is JArray existing) return existing;

            if (!create) return null;

            JArray created = new JArray();
            Put(path, created);
            return created;
        }

        public JObject ObjectAt(string path, bool create = false)
        {
            JToken token = _root.SelectToken(path);
            if (token is JObject existing) return existing;

            if (!create) return null;

            JObject created = new JObject();
            Put(path, created);
            return created;
        }

        private void Put(string path, JToken value)
        {
            string[] steps = path.Split('.');
            JObject parent = _root;

            for (int i = 0; i < steps.Length - 1; i++)
            {
                JObject next = parent[steps[i]] as JObject;

                if (next == null)
                {
                    next = new JObject();
                    parent[steps[i]] = next;
                }

                parent = next;
            }

            parent[steps[steps.Length - 1]] = value;
        }

        /// <summary>
        /// The structural problems: required fields, closed sets, internal references.
        /// **This is what blocks a save** - a broken file is broken on every machine.
        /// </summary>
        public ValidationResult Validate()
        {
            Config config = AsConfig(out string error);

            if (config == null)
            {
                return new ValidationResult(new[]
                {
                    new ValidationIssue("(document)", error ?? "This is not a configuration file.")
                });
            }

            return ConfigValidator.Validate(config);
        }

        /// <summary>
        /// The problems that depend on this machine: a path that exists, a ${VAR} that
        /// resolves. **Reported but never blocking** - a configuration being prepared here
        /// for another station is not wrong because a drive is not mapped on this one.
        /// </summary>
        public ValidationResult ValidateEnvironment()
        {
            Config config = AsConfig(out _);
            return config == null ? ValidationResult.Valid : EnvironmentValidator.Validate(config);
        }

        /// <returns>Null on success, or a sentence naming what went wrong.</returns>
        public string Save() => Save(out string _);

        /// <param name="note">
        /// Something that is worth saying but did not stop the save — today, only the JSON
        /// Schema failing to be written beside the file. It is deliberately not folded into
        /// the return value: the configuration did save, and a caller that treats "could not
        /// write the schema" as a failed save would be wrong about the one thing that
        /// matters.
        /// </param>
        /// <returns>Null on success, or a sentence naming what went wrong.</returns>
        public string Save(out string note)
        {
            note = null;

            if (string.IsNullOrWhiteSpace(Path)) return "There is nowhere to save this yet.";

            try
            {
                // Before serialising, so the $schema it adds is part of what gets written
                // and part of what _saved compares against - otherwise the document would
                // read as dirty the instant it was saved.
                note = Join(ConfigSchema.Ensure(_root, Path), ProjectGitIgnore.Ensure(Path));

                string text = Serialise();

                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));

                // No BOM. Core's loader skips one when reading - it has to, because editors
                // add them - but writing one would make this file need that workaround.
                SafeFile.Write(Path, temporary => File.WriteAllText(temporary, text, new UTF8Encoding(false)), refuseReadOnly: true);

                _saved = text;
                return null;
            }
            catch (Exception exception)
            {
                return "It could not be saved: " + exception.Message;
            }
        }

        /// <summary>
        /// Both companion files report the same way and neither is fatal, so whichever of
        /// them had something to say gets said. Nulls, the ordinary case, collapse to null.
        /// </summary>
        private static string Join(string first, string second)
        {
            if (string.IsNullOrEmpty(first)) return string.IsNullOrEmpty(second) ? null : second;

            return string.IsNullOrEmpty(second) ? first : first + "  " + second;
        }

        /// <summary>
        /// The tree as Core sees it. Round-tripping through the text is deliberate: it is
        /// the same path the Add-In takes when it loads the file, so the editor cannot
        /// validate something the Add-In would read differently.
        /// </summary>
        private Config AsConfig(out string error)
        {
            error = null;

            try
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(Serialise());

                using (MemoryStream stream = new MemoryStream(bytes, false))
                {
                    ConfigLoadResult result = ConfigLoader.Load(stream, Path);

                    if (result.Succeeded) return result.Config;

                    error = result.Error;
                    return null;
                }
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return null;
            }
        }

        private string Serialise() => _root.ToString(Formatting.Indented);
    }
}
