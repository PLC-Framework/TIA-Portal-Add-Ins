using System;

using Core.Handoff;

using Newtonsoft.Json.Linq;

namespace Satellite.ConfigEditor.Handoff
{
    /// <summary>
    /// Reads the payload the Add-In hands over; <see cref="HandoffInput"/> fetches the text.
    ///
    /// A malformed payload opens an empty window instead of killing the process - **saying so**,
    /// through <see cref="EditorRequest.Problem"/>, rather than looking like a window started by
    /// hand.
    /// </summary>
    public static class HandoffReader
    {
        public static EditorRequest Read(string[] arguments)
        {
            string json = HandoffInput.Read(arguments, out string problem);

            if (problem != null) return EditorRequest.Unreadable(problem);
            if (string.IsNullOrWhiteSpace(json)) return EditorRequest.Empty;

            try
            {
                JObject document = JObject.Parse(json);

                return new EditorRequest(
                    document["projectDirectory"]?.Value<string>(),
                    document["projectName"]?.Value<string>()
                        ?? document["project"]?["name"]?.Value<string>());
            }
            catch (Exception exception)
            {
                // Everything here can be typed by hand, so an empty form beats a dead
                // process - but it is not a window nobody sent anything to.
                return EditorRequest.Unreadable(HandoffInput.Unreadable(exception));
            }
        }
    }
}
