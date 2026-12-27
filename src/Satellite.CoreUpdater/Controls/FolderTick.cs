using System.Windows.Controls;

namespace Satellite.CoreUpdater.Controls
{
    /// <summary>
    /// The tick box of a folder: ticked, unticked, or neither while only part of what is under
    /// it is ticked.
    ///
    /// **Pressed half-way it ticks everything**, where a plain <see cref="CheckBox"/> would
    /// clear it: nobody presses a half-ticked folder to lose what they had chosen. Overridden
    /// here rather than handled on the click, so that the space bar and a screen reader, which
    /// toggle without one, do the same.
    /// </summary>
    internal sealed class FolderTick : CheckBox
    {
        protected override void OnToggle()
        {
            IsChecked = IsChecked != true;
        }
    }
}
