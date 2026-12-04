using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace PoeRedux.Views;

public partial class MonsterIconsView : UserControl
{
    public MonsterIconsView()
    {
        InitializeComponent();
        AddHandler(Button.ClickEvent, (_, e) =>
        {
            if (e.Source is not Button button)
                return;
            // A click on an icon in the picker picks it (the button's command) and closes the picker.
            if (button.Classes.Contains("iconcell"))
                button.FindLogicalAncestorOfType<Popup>()?.Close();
            else if (button.Classes.Contains("iconpick"))
                ScrollToPicked(button);
        }, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    /// <summary>Scrolls the icon in use into view in the picker of <paramref name="pickButton"/>, once it is laid out.</summary>
    internal static void ScrollToPicked(Button pickButton)
    {
        if (pickButton.Flyout is Flyout { Content: Control content })
            Dispatcher.UIThread.Post(() => content.GetVisualDescendants().OfType<Button>()
                .FirstOrDefault(b => b.Classes.Contains("selected"))?.BringIntoView(), DispatcherPriority.Background);
    }
}
