namespace Loupedeck.KeypadTestPlugin
{
    using System;

    // One key that counts presses. If the number on the MX Keypad LCD goes up
    // when you press the key, the plugin is loaded and can update key images.

    public class CounterCommand : PluginDynamicCommand
    {
        private Int32 _counter = 0;

        public CounterCommand()
            : base(displayName: "Press Counter", description: "Counts button presses", groupName: "Test")
        {
        }

        protected override void RunCommand(String actionParameter)
        {
            this._counter++;
            this.ActionImageChanged();
            PluginLog.Info($"Counter value is {this._counter}");
        }

        protected override String GetCommandDisplayName(String actionParameter, PluginImageSize imageSize) =>
            $"Presses{Environment.NewLine}{this._counter}";

        // Draw the count ourselves too, so we also learn whether custom images render on the key LCD.
        protected override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize)
        {
            using (var bitmap = new BitmapBuilder(imageSize))
            {
                bitmap.Clear(new BitmapColor(20, 40, 90));
                bitmap.DrawText($"Test{Environment.NewLine}{this._counter}", BitmapColor.White);
                return bitmap.ToImage();
            }
        }
    }
}
