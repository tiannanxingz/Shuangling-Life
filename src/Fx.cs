using System;
using System.Windows;
using System.Windows.Media;
class SpriteFX : FrameworkElement
{
    int id; double time, phase, index, x, y;
    static readonly Brush ice = Ui.Brush("#B6EFFF"), white = Ui.Brush("#FFFCF5"), gold = Ui.Brush("#FFD895"), pink = Ui.Brush("#F6AABE"), violet = Ui.Brush("#D2C0FF");
    public void Render(int key, double t, double p, double frame, double sx, double sy)
    {
        if (key != 5 && key != 17 && key != 19 && key != 27 && key != 28 && key != 8)
            key = 0;
        if (key == 0 && id == 0)
            return;
        id = key;
        time = t;
        phase = p;
        index = frame;
        x = sx;
        y = sy;
        InvalidateVisual();
    }
    void Flake(DrawingContext dc, double cx, double cy, double r, Brush b, double a)
    {
        if (a <= 0)
            return;
        dc.PushOpacity(Math.Min(1, a));
        dc.DrawEllipse(b, null, new Point(cx, cy), r, r * .24);
        dc.DrawEllipse(b, null, new Point(cx, cy), r * .23, r * 1.25);
        dc.Pop();
    }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        switch (id)
        {
            case 17:
                double age = (time % Actions.Length(id)) - .84;
                if (age < 0 || age > 1)
                    break;
                for (int i = 0; i < 16; i++)
                {
                    double a = (i * 2.4), vx = 65 + 48 * Math.Sin(i * 83), vy = 145 + 50 * Math.Cos(i * 42);
                    double px = 160 + Math.Sin(a) * (52 + vx * age), py = 195 - 50 * Math.Cos(a) - vy * age + 218 * age * age;
                    Flake(dc, px, py, 3.7 + Math.Cos(i), i % 2 == 0 ? gold : white, Math.Sin(age * Math.PI));
                }
                break;
            case 28:
                double strength = Math.Pow(index / 72, 1.5);
                for (int i = 0; i < 21; i++)
                {
                    double z = (i * .314 + time * .50) % 1, a = time * .9 + i * 2.4;
                    Flake(dc, 158 + Math.Cos(a) * (26 + 120 * z) * strength, 201 + Math.Sin(a) * (27 + 125 * z) * strength - z * 30, 2.2 + 2.1 * Math.Sin(z * Math.PI), i % 3 == 0 ? white : ice, Math.Sin(z * Math.PI) * strength);
                }
                break;
            case 19:
                for (int i = 0; i < 6; i++)
                {
                    var life = (time * .75 + i * .37) % 1;
                    Flake(dc, 160 + (i % 2 == 0 ? 1 : -1) * (60 + 9 * i + life * 20), 220 - 82 * life - 6 * i, 5 * Math.Sin(Math.PI * life), i % 2 == 0 ? pink : gold, index / 120.0);
                }
                break;
            case 27:
                for (int i = 0; i < 10; i++)
                {
                    double z = (time + i * .31) % 1;
                    Flake(dc, 160 + x + (i % 2 == 0 ? 1 : -1) * (104 + Math.Sin(i * 12) * 15 + 18 * z), 240 + y + 100 * z, 2.0 + Math.Sin(i), i % 2 == 0 ? white : violet, Math.Sin(z * Math.PI) * .85);
                }
                break;
            case 8:
                for (int i = 0; i < 5; i++)
                {
                    double z = (time * .17 + i * .31) % 1;
                    Flake(dc, 134 + 25 * i + 15 * Math.Sin(time * .6 + i), 183 + 65 * z, 3.3, white, Math.Sin(Math.PI * z) * .72);
                }
                break;
            case 5:
                for (int i = 0; i < 8; i++)
                {
                    var z = (time * .9 + i * .13) % 1;
                    dc.PushOpacity(.22 * Math.Sin(z * Math.PI));
                    dc.DrawEllipse(white, null, new Point(146 + 4 * Math.Sin(z * 7 + time), 204 - index * .33 - z * 30), 1.5 + z, 3);
                    dc.Pop();
                }
                break;
        }
    }
}
