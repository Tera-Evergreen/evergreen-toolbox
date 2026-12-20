using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Focus39;

// Quicksand has proportional figures. Reserve one cell per digit so only the
// changed digits move, with a slimmer slot for the colon.
public sealed class ClockFace : ContentControl
{
    readonly StackPanel row = new() { Orientation = Orientation.Horizontal };
    string text = "";

    public ClockFace()
    {
        Focusable = false;
        Content = row;
    }

    public string Text
    {
        get => text;
        set
        {
            if (text == value) return;
            while (row.Children.Count > value.Length)
                row.Children.RemoveAt(row.Children.Count - 1);
            while (row.Children.Count < value.Length)
                row.Children.Add(new TextBlock { TextAlignment = TextAlignment.Center });

            for (int i = 0; i < value.Length; i++)
            {
                var cell = (TextBlock)row.Children[i];
                if (text.Length != value.Length)
                    cell.Width = Math.Ceiling(FontSize * (value[i] == ':' ? .29 : .625));
                if (text.Length != value.Length || text[i] != value[i])
                    cell.Text = value[i].ToString();
            }
            text = value;
            AutomationProperties.SetName(this, value);
        }
    }
}
