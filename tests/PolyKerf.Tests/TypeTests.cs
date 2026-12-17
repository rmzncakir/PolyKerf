using System;
using System.Globalization;
using Xunit;

namespace PolyKerf.Tests;

// The members of the public types that the operations themselves don't use.
public class TypeTests
{
    [Fact]
    public void Rect64_measures_and_compares()
    {
        var rect = new Rect64(0, 10, 40, 30);

        Assert.Equal(40, rect.Width);
        Assert.Equal(20, rect.Height);
        Assert.Equal(new Point64(20, 20), rect.MidPoint());
        Assert.False(rect.IsEmpty());
        Assert.True(new Rect64(5, 5, 5, 9).IsEmpty());

        // a point on the edge isn't inside, a rectangle on it is
        Assert.True(rect.Contains(new Point64(1, 11)));
        Assert.False(rect.Contains(new Point64(0, 20)));
        Assert.True(rect.Contains(new Rect64(0, 10, 40, 30)));
        Assert.False(rect.Contains(new Rect64(0, 10, 41, 30)));
        Assert.True(rect.Intersects(new Rect64(40, 30, 50, 50)));
        Assert.False(rect.Intersects(new Rect64(41, 0, 50, 50)));

        Assert.True(rect == new Rect64(0, 10, 40, 30));
        Assert.True(rect != new Rect64(0, 10, 40, 31));
        Assert.True(rect.Equals((object)new Rect64(0, 10, 40, 30)));
        Assert.False(rect.Equals((object)new RectD(0, 10, 40, 30)));
        Assert.Equal(new Rect64(0, 10, 40, 30).GetHashCode(), rect.GetHashCode());
        Assert.Equal("0,10,40,30", rect.ToString());
    }

    [Fact]
    public void RectD_measures_and_compares()
    {
        var rect = new RectD(0, 1, 4, 3.5);

        Assert.Equal(4, rect.Width);
        Assert.Equal(2.5, rect.Height);
        Assert.Equal(new PointD(2, 2.25), rect.MidPoint());
        Assert.False(rect.IsEmpty());
        Assert.True(new RectD(0, 1, -1, 3).IsEmpty());

        Assert.True(rect.Contains(new PointD(0.5, 1.5)));
        Assert.False(rect.Contains(new PointD(4, 2)));
        Assert.True(rect.Contains(new RectD(0, 1, 4, 3.5)));
        Assert.False(rect.Contains(new RectD(-0.5, 1, 4, 3.5)));
        Assert.True(rect.Intersects(new RectD(4, 3.5, 5, 5)));
        Assert.False(rect.Intersects(new RectD(4.5, 0, 5, 5)));

        Assert.True(rect == new RectD(0, 1, 4, 3.5));
        Assert.True(rect != new RectD(0, 1, 4, 3));
        Assert.True(rect.Equals((object)new RectD(0, 1, 4, 3.5)));
        Assert.False(rect.Equals((object)new Rect64(0, 1, 4, 3)));
        Assert.Equal(new RectD(0, 1, 4, 3.5).GetHashCode(), rect.GetHashCode());
    }

    [Fact]
    public void Points_add_subtract_and_compare()
    {
        Assert.Equal(new Point64(4, -1), new Point64(1, 2) + new Point64(3, -3));
        Assert.Equal(new Point64(-2, 5), new Point64(1, 2) - new Point64(3, -3));
        Assert.False(new Point64(1, 2).Equals((object)new PointD(1, 2)));

        var pt = new PointD(new Point64(3, -7));

        Assert.Equal(new PointD(3, -7), pt);
        Assert.True(pt != new PointD(3, -7.5));
        Assert.Equal(new PointD(3, -7).GetHashCode(), pt.GetHashCode());
        Assert.False(pt.Equals((object)new Point64(3, -7)));
    }

    [Fact]
    public void Text_is_the_same_in_every_culture()
    {
        CultureInfo culture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");

            Assert.Equal("1,2, -3,4", new Path64 { new(1, 2), new(-3, 4) }.ToString());
            Assert.Equal("1,2\n5,6", new Paths64 { new() { new(1, 2) }, new() { new(5, 6) } }.ToString());
            Assert.Equal("1.5,2, -3,0.25", new PathD { new(1.5, 2), new(-3, 0.25) }.ToString());
            Assert.Equal("1.5,2\n5,6", new PathsD { new() { new(1.5, 2) }, new() { new(5, 6) } }.ToString());
            Assert.Equal("0,1.5,4,3", new RectD(0, 1.5, 4, 3).ToString());
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void ClippingException_keeps_its_message()
    {
        var inner = new InvalidOperationException();

        Assert.Equal("The polygon operation failed.", new ClippingException().Message);
        Assert.Equal("Failed.", new ClippingException("Failed.").Message);
        Assert.Same(inner, new ClippingException("Failed.", inner).InnerException);
    }

    [Fact]
    public void ClipperD_gives_what_the_functions_give()
    {
        PathsD squares =
        [
            [new(0, 0), new(1.5, 0), new(1.5, 1.5), new(0, 1.5)],
            [new(1, 1), new(2.25, 1), new(2.25, 2.25), new(1, 2.25)],
        ];
        var clipper = new ClipperD(3);
        var solution = new PathsD();

        clipper.AddSubject(new PathsD { squares[0] });
        clipper.AddClip(new PathsD { squares[1] });

        Assert.True(clipper.Execute(ClipType.Xor, FillRule.NonZero, solution));
        Assert.Equal(Clipper.Xor(new PathsD { squares[0] }, new PathsD { squares[1] }, FillRule.NonZero, 3).ToString(),
            solution.ToString());
        Assert.Equal(1.5 * 1.5 + 1.25 * 1.25 - 2 * 0.5 * 0.5, Clipper.Area(solution), 9);
    }
}
