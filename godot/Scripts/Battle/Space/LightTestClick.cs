using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>For our own check of the light test (`-- --light-test-click`): a real mouse click on its button in Battle test mode, nothing else. From there the test runs by itself, as it does for a player.</summary>
public static class LightTestClick
{
    public static void Start(Control main) => main.GetTree().CreateTimer(1).Timeout += () =>
    {
        var button = main.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.Text == "Speed test of the new look");
        if (button == null || !button.IsVisibleInTree()) { GD.PrintErr("The button of the speed test is not on the screen"); main.GetTree().Quit(1); return; }
        for (Node p = button.GetParent(); p != null; p = p.GetParent()) if (p is ScrollContainer s) { s.EnsureControlVisible(button); break; }
        main.GetTree().CreateTimer(0.3).Timeout += () =>
        {
            var at = main.GetViewport().GetScreenTransform() * button.GetGlobalRect().GetCenter(); Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
            foreach (bool down in new[] { true, false }) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at });
        };
    };
}
