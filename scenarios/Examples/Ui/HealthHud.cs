using DisplayKit.Elements;
using DisplayKit.Enums;
using UnityEngine;
using UnityEngine.UIElements;

namespace Examples.Ui
{
    /// <summary>A per-player canvas; each instance is spawned only to one ReferenceHub.</summary>
    public sealed class HealthHud
    {
        private readonly DisplayCanvas _canvas;
        private readonly DisplayText _healthText;
        private readonly DisplayElement _fill;
        private readonly float _maxHealth;

        public DisplayCanvas Canvas => _canvas;

        public HealthHud(ReferenceHub hub, string playerName, float maxHealth)
        {
            _maxHealth = maxHealth;
            _canvas = DisplayCanvas.Create();
            _canvas.SortOrder = 100;
            _canvas.Size.Width = Length.Percent(100f);
            _canvas.Position.Top = 18f;
            _canvas.Align.AlignItems = Align.Stretch;
            _canvas.Flex.Direction = FlexDirection.Column;
            //_canvas.Display.Opacity = 0.1f;

            DisplayElement card = _canvas.AddElement();
            card.Size.Width = 430f;
            card.Size.Height = 68f;
            card.Background.Color = new Color(0.025f, 0.035f, 0.055f, 0.86f);
            card.Border.Width = 1f;
            card.Border.Color = new Color(1f, 1f, 1f, 0.18f);
            card.Border.Radius = 10f;
            card.Spacing.PaddingLeft = 14f;
            card.Spacing.PaddingRight = 14f;
            card.Spacing.PaddingTop = 9f;
            card.Spacing.PaddingBottom = 9f;
            card.Flex.Direction = FlexDirection.Column;

            DisplayElement header = card.AddElement();
            header.Flex.Direction = FlexDirection.Row;
            header.Align.JustifyContent = Justify.SpaceBetween;
            header.Align.AlignItems = Align.Center;

            DisplayText name = header.AddText(playerName);
            name.Text.Font = FontType.RobotoBold;
            name.Text.FontSize = 16f;
            name.Text.Color = new Color(0.92f, 0.96f, 1f, 1f);

            _healthText = header.AddText($"{maxHealth:F0} / {maxHealth:F0}");
            _healthText.Text.Font = FontType.RobotoMonoRegular;
            _healthText.Text.FontSize = 14f;
            _healthText.Text.Color = new Color(0.62f, 0.88f, 0.68f, 1f);

            DisplayElement track = card.AddElement();
            track.Size.Width = Length.Percent(100f);
            track.Size.Height = 11f;
            track.Spacing.MarginTop = 9f;
            track.Background.Color = new Color(0.12f, 0.14f, 0.18f, 1f);
            track.Border.Radius = 5f;

            _fill = track.AddElement();
            _fill.Size.Width = Length.Percent(100f);
            _fill.Size.Height = Length.Percent(100f);
            _fill.Background.Color = new Color(0.30f, 0.85f, 0.48f, 1f);
            _fill.Border.Radius = 5f;

            _canvas.Spawn(hub);
        }

        public void SetHealth(float health)
        {
            float clamped = Mathf.Clamp(health, 0f, _maxHealth);
            float percent = _maxHealth <= 0f ? 0f : clamped / _maxHealth;

            _healthText.Content = $"{clamped:F0} / {_maxHealth:F0}";
            _fill.Size.Width = Length.Percent(percent * 100f);

            if (percent > 0.6f)
                _fill.Background.Color = new Color(0.30f, 0.85f, 0.48f, 1f);
            else if (percent > 0.3f)
                _fill.Background.Color = new Color(0.95f, 0.76f, 0.25f, 1f);
            else
                _fill.Background.Color = new Color(0.95f, 0.32f, 0.32f, 1f);
        }

        public void Destroy() => _canvas.Destroy();
    }
}
