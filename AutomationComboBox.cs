using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace ChordSheetConverter;

public class AutomationComboBox : ComboBox
{
    protected override AutomationPeer OnCreateAutomationPeer() => new ComboBoxPeer(this);

    private sealed class ComboBoxPeer(ComboBox owner) : ComboBoxAutomationPeer(owner)
    {
        public override object? GetPattern(PatternInterface pattern)
        {
            // WPF 8.0.31 returns the ComboBox peer for Scroll while closed,
            // although it does not implement IScrollProvider. UIA then throws
            // InvalidCastException when wrapping it. Only the open list scrolls.
            // https://github.com/dotnet/wpf/blob/v8.0.31/src/Microsoft.DotNet.Wpf/src/PresentationFramework/System/Windows/Automation/Peers/ComboBoxAutomationPeer.cs
            if(pattern==PatternInterface.Scroll && !((ComboBox)Owner).IsDropDownOpen)
                return null;

            return base.GetPattern(pattern);
        }
    }
}
