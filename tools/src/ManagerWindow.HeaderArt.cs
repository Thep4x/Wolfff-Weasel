using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace RimeBar
{
    public partial class ManagerWindow
    {
        private static Brush HeaderWash(string left, string right)
        {
            var wash = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(left),
                (Color)ColorConverter.ConvertFromString(right), 0);
            wash.Freeze();
            return wash;
        }

        private static UIElement HeaderScene(string name)
        {
            if (name == "summer_ascii")
            {
                var sea = new StackPanel();
                Action<string, string> line = (text, color) => sea.Children.Add(new TextBlock {
                    Text = text, FontFamily = new FontFamily("Consolas"), FontSize = 11,
                    LineHeight = 10, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                    Foreground = Theme.BrushFromHex(color) });
                line(@" \ | /      /|    _ _", "#FFDA78");
                line(@"--(o)--    /_|\    v ", "#FFF2C3");
                line(@"~ ~ ~ ~ ~ \___/ ~ ~ ~", "#80EADB");
                return sea;
            }

            var art = new Canvas { Width = 180, Height = 32 };
            Action<string, string> paint = (color, path) => {
                var geometry = Geometry.Parse(path);
                geometry.Freeze();
                art.Children.Add(new Path { Data = geometry, Fill = Theme.BrushFromHex(color) });
            };
            if (name == "taro")
            {
                // Distant hills, crescent, stars and two bats.
                paint("#9169AB", "M0 28 Q32 16 70 26 Q105 14 131 23 Q155 19 180 28 Z");
                paint("#FFE4A3", "M49 2 A11 11 0 1 0 61 17 A12 12 0 0 1 49 2");
                paint("#FFDE9B", "M17 8l1 4 4 1 -4 1 -1 4 -1 -4 -4 -1 4 -1Z M144 3l1 4 4 1 -4 1 -1 4 -1 -4 -4 -1 4 -1Z M67 5h3v3h-3Z M164 18h3v3h-3Z");
                paint("#321E4C", "M72 14 Q76 11 81 15 L82 12 84 15 86 12 86 15 Q91 11 96 14 Q90 15 91 19 Q87 17 84 21 Q81 17 77 19 Q78 15 72 14 M91 4 Q95 3 98 6 Q101 3 105 4 L98 10Z");
                // Pumpkin lobes, curling stem and candlelit face.
                paint("#B6D9A2", "M117 12 Q113 4 123 2 L125 5 Q118 5 121 12Z");
                paint("#EF8348", "M118 10 C96 2 95 34 118 29 C140 34 141 2 118 10");
                paint("#FFAB62", "M118 9 C104 6 104 32 118 30 C132 32 132 6 118 9");
                paint("#542F59", "M108 19l4 -5 3 5Z M121 19l3 -5 4 5Z M110 22h6v2h3v-2h7Q118 33 110 22");
            }
            else if (name == "choco")
            {
                var heart = Geometry.Parse("M2 0h4v2h2v-2h4v2h2v4h-2v2h-2v2h-2v2h-2v-2h-2v-2h-2v-2h-2v-4h2Z");
                heart.Freeze();
                for (int x = 63; x <= 103; x += 20)
                {
                    var pixel = new Path { Data = heart, Fill = Theme.BrushFromHex(x == 103 ? "#FFDC91" : "#FF907C") };
                    Canvas.SetLeft(pixel, x);
                    Canvas.SetTop(pixel, 10);
                    art.Children.Add(pixel);
                }
            }
            else if (name == "lavender")
            {
                paint("#D9DFFA", "M0 19 Q42 -4 90 16 T180 13 Q140 39 90 20 T0 19");
                paint("#B5BFEF", "M29 22 Q66 4 98 14 T163 11 Q138 30 98 16 T29 22");
                paint("#8592D9", "M117 2l1 5 5 1 -5 1 -1 5 -1 -5 -5 -1 5 -1Z");
            }
            else
            {
                art.Opacity = 0.45;
                paint("#92DAFF", "M36 22h8v4h-8Z M48 18h12v8h-12Z M64 14h16v12h-16Z M84 10h20v16h-20Z M108 6h24v20h-24Z");
            }
            return art;
        }
    }
}
