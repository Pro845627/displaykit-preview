using DisplayKit.Elements;
using DisplayKit.Enums;
using UnityEngine;
using UnityEngine.UIElements;

namespace Examples.Ui
{
    /// <summary>
    /// A globally spawned banner whose initial visibility is controlled and whose visibility is
    /// later changed per player. This exercises the real Spawn/Show/Hide protocol.
    /// </summary>
    public sealed class BannerHud
    {
        public DisplayCanvas Canvas { get; }
        public DisplayText Title { get; }

        public BannerHud()
        {
            Canvas = DisplayCanvas.Create();
            Canvas.DefaultVisibility = CanvasVisibility.Hidden;
            Canvas.Flex.Grow = 1f;
            Canvas.Align.AlignItems = Align.Center;
            Canvas.Align.JustifyContent = Justify.Center;

            DisplayElement panel = Canvas.AddElement();
            panel.Size.Width = 520f;
            panel.Size.Height = 96f;
            panel.Background.Color = new Color(0.05f, 0.07f, 0.11f, 0.94f);
            panel.Border.Width = 2f;
            panel.Border.Color = new Color(1f, 0.72f, 0.24f, 0.9f);
            panel.Border.Radius = 14f;
            panel.Align.AlignItems = Align.Center;
            panel.Align.JustifyContent = Justify.Center;

            Title = panel.AddText("Server announcement");
            Title.Text.Font = FontType.RobotoBold;
            Title.Text.FontSize = 26f;
            Title.Text.Color = new Color(1f, 0.86f, 0.58f, 1f);
            Title.Text.Align = TextAnchor.MiddleCenter;

            Canvas.Spawn();
        }

        public void SetText(string text) => Title.Content = text;
        public void Show() => Canvas.Show();
        public bool Show(ReferenceHub hub) => Canvas.Show(hub);
        public bool Hide(ReferenceHub hub) => Canvas.Hide(hub);
        public void Hide() => Canvas.Hide();
        public void Destroy() => Canvas.Destroy();
    }
}
