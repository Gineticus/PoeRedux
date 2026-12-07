using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;

namespace PoeRedux.Views;

public partial class ColorModsView : UserControl
{
    public ColorModsView()
    {
        InitializeComponent();
        // A click on a group in a line's menu sets the group (the button's command) and closes the menu.
        AddHandler(Button.ClickEvent, (_, e) =>
        {
            if (e.Source is Button { Classes: var classes } button && classes.Contains("menuitem"))
                button.FindLogicalAncestorOfType<Popup>()?.Close();
        }, RoutingStrategies.Bubble, handledEventsToo: true);
    }
}
