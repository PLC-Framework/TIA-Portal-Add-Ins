using System;
using System.Collections.Generic;

using Core.Handoff;

using Newtonsoft.Json.Linq;

namespace Satellite.DataBlockSnapshot.Handoff
{
    /// <summary>
    /// Reads the payload the Add-In hands over; <see cref="HandoffInput"/> fetches the text.
    /// </summary>
    public static class HandoffReader
    {
        public static SnapshotRequest Read(string[] arguments)
        {
            string json = HandoffInput.Read(arguments, out string problem);

            if (problem != null) return SnapshotRequest.Unreadable(problem);
            if (string.IsNullOrWhiteSpace(json)) return SnapshotRequest.Empty;

            try
            {
                return Parse(json);
            }
            catch (Exception exception)
            {
                // A malformed handoff must not stop the window from opening: everything
                // in it can be typed by hand, so an empty form beats a dead process - but
                // it is not a window nobody sent anything to, and it says so.
                return SnapshotRequest.Unreadable(HandoffInput.Unreadable(exception));
            }
        }

        private static SnapshotRequest Parse(string json)
        {
            JObject document = JObject.Parse(json);

            return new SnapshotRequest(
                document["projectDirectory"]?.Value<string>(),
                document["plc"]?["name"]?.Value<string>(),
                Strings(document["plc"]?["addresses"]),
                Strings(document["dataBlocks"]));
        }

        private static IReadOnlyList<string> Strings(JToken token)
        {
            List<string> values = new List<string>();
            if (!(token is JArray array)) return values;

            foreach (JToken entry in array)
            {
                string value = entry?.Value<string>();
                if (!string.IsNullOrWhiteSpace(value)) values.Add(value.Trim());
            }

            return values;
        }
    }
}
