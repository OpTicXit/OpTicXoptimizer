using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace OpTicX.App.Controls
{
    // "Undo: every option..." with the words up to the colon in bold, so a block of short paragraphs can be skimmed.
    public static class Lead
    {
        public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached("Text", typeof(string), typeof(Lead),
            new PropertyMetadata(null, (d, e) => Show((TextBlock)d, e.NewValue as string ?? "")));
        public static string GetText(DependencyObject d) => (string)d.GetValue(TextProperty);
        public static void SetText(DependencyObject d, string value) => d.SetValue(TextProperty, value);

        static void Show(TextBlock block, string text)
        {
            var cut = text.IndexOf(':') + 1;
            block.Inlines.Clear();
            if (cut > 0)
            {
                var lead = new Run(text.Substring(0, cut)) { FontWeight = FontWeights.SemiBold };
                lead.SetResourceReference(TextElement.ForegroundProperty, "Text.Primary");
                block.Inlines.Add(lead);
            }
            block.Inlines.Add(new Run(text.Substring(cut)));
        }
    }
}
