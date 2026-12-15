using UnityEngine;
using UnityEngine.UIElements;
using DisplayKit.Elements;

namespace Examples
{
    public partial class NewDisplay
    {
        public DisplayCanvas Canvas;
        private DisplayElement Element0;
        private DisplayText Label0;

        public void InitializeComponent()
        {
            ///
            /// Canvas
            ///
            Canvas = DisplayCanvas.Create();
            Canvas.Flex.Grow = 1f;

            ///
            /// Element0
            ///
            Element0 = Canvas.AddElement();
            Element0.Flex.Grow = 1f;
            Element0.Background.Color = new Color(0f, 0f, 0f, 0.808f);

            ///
            /// Label0
            ///
            Label0 = Element0.AddText();
            Label0.Content = "Text";
            Label0.Text.FontSize = new Length(218f, LengthUnit.Pixel);
            Label0.Text.Color = new Color(1f, 1f, 1f, 1f);
        }
    }
}
