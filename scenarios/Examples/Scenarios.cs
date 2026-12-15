using DisplayKit.Preview;
using Examples.Ui;

namespace Examples
{
    /// <summary>
    /// Trial scenarios. The UI classes used here are compiled against the real
    /// Northwood.SCPSL.dll and call the real DisplayCanvas / DisplayElement / DisplayText API.
    /// </summary>
    public static class Scenarios
    {
        [DisplayKitScenario("测试",
            Description = "123")]
        public static void Test(PreviewContext ctx)
        {
            //ctx.AddPlayer("Alice");
            NewDisplay hud = new NewDisplay();
            hud.InitializeComponent();
            hud.Canvas.Spawn();
            //ctx.Frame("still visible");
        }
    }
}
