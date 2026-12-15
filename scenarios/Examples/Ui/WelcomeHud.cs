using DisplayKit.Elements;
using DisplayKit.Enums;
using UnityEngine;
using UnityEngine.UIElements;

namespace Examples.Ui
{
    /// <summary>A minimal global canvas written with the real DisplayKit API.</summary>
    public sealed class WelcomeHud
    {
        public DisplayCanvas Canvas { get; }
        public DisplayText Title { get; }

        public WelcomeHud()
        {
            Canvas = DisplayCanvas.Create();
            Canvas.DefaultVisibility = CanvasVisibility.Visible;
            Canvas.Flex.Grow = 1f;
            Canvas.Align.AlignItems = Align.Center;
            Canvas.Align.JustifyContent = Justify.Center;

            // Set inherited text defaults on the canvas, then override them where needed.
            Canvas.Text.Color = new Color(0.92f, 0.96f, 1f, 1f);
            Canvas.Text.Font = FontType.RobotoRegular;

            DisplayElement card = Canvas.AddElement();
            card.Size.Width = 620f;
            card.Size.Height = 170f;
            card.Background.Color = new Color(0.035f, 0.045f, 0.065f, 0.92f);
            card.Border.Width = 1f;
            card.Border.Color = new Color(0.30f, 0.75f, 1f, 0.55f);
            card.Border.Radius = 16f;
            card.Spacing.PaddingTop = 24f;
            card.Spacing.PaddingBottom = 24f;
            card.Spacing.PaddingLeft = 32f;
            card.Spacing.PaddingRight = 32f;
            card.Flex.Direction = FlexDirection.Column;
            card.Align.AlignItems = Align.FlexStart;
            card.Align.JustifyContent = Justify.Center;

            Title = card.AddText("SCP:SL 15.0 DisplayKit");
            Title.Text.Font = FontType.RobotoBold;
            Title.Text.FontSize = 38f;
            Title.Text.Color = Color.white;
            Title.Text.Align = TextAnchor.MiddleLeft;
            Title.Text.TextShadow = new TextShadow
            {
                color = new Color(0, 0, 0, 0.6f),
                offset = new Vector2(2f, 2f),
                blurRadius = 4f
            };

            DisplayElement rule = card.AddElement();
            rule.Size.Width = Length.Percent(100f);
            rule.Size.Height = 2f;
            rule.Spacing.MarginTop = 10f;
            rule.Spacing.MarginBottom = 10f;
            rule.Background.Color = new Color(0.30f, 0.75f, 1f, 0.45f);

            DisplayText subtitle = card.AddText("Rendered from the real Northwood.SCPSL.dll — no display stub");
            subtitle.Text.Font = FontType.RobotoRegular;
            subtitle.Text.FontSize = 18f;
            subtitle.Text.Color = new Color(0.70f, 0.78f, 0.86f, 1f);
            subtitle.Text.Align = TextAnchor.MiddleLeft;
            subtitle.Text.Wrap = WhiteSpace.Normal;

            DisplayText footer = card.AddText("northwood.scpsl  ·  UI Toolkit  ·  preview");
            footer.Text.Font = FontType.RobotoMonoRegular;
            footer.Text.FontSize = 13f;
            footer.Text.Color = new Color(0.45f, 0.78f, 0.95f, 1f);
            footer.Text.Align = TextAnchor.MiddleLeft;
            footer.Spacing.MarginTop = 14f;
        }

        public void Show() => Canvas.Show();
        public void Hide() => Canvas.Hide();
        public void Destroy() => Canvas.Destroy();
    }

}
