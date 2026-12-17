# PolyKerf

Polygon clipping (union, difference, intersection), offsetting and triangulation for .NET.

**Status: early work, nothing to use yet.**

PolyKerf is a C# port of [Clipper2](https://github.com/PolyClipping/Clipper2), whose own C# version is no longer maintained. It is a separate project and is not affiliated with Clipper2 or its authors.

## Differences from Clipper2

Results match those of Clipper2's C++ version 3.0 point for point, as far as the [tests](#tests) reach. The names are close to those of its former C# version. These things differ:

**Bad input is refused instead of giving an empty or wrong result**

- A coordinate or a distance that isn't a number, or is too large, throws an `ArgumentOutOfRangeException`. Coordinates, multiplied by 10 to the power of the kept decimals, can go up to 2^61 - 1. That also holds for the results of `InflatePaths` and `Minkowski`.
- If the engine fails, the functions of `Clipper` and `Minkowski`, and `ClipperOffset.Execute`, throw a `ClippingException`.
- `RamerDouglasPeucker` refuses a negative distance.

**Other behaviour**

- Coordinates come back from their decimals by division, so a point that has no more than the kept decimals comes back unchanged.
- An offset's full circle gets at most 2^20 edges, however small the arc tolerance is.
- `GetBounds` returns an empty rectangle at the origin if there are no points, and passes on a coordinate that isn't a number.

**Left out**

- Open paths in clipping, `PolyTree` results, Z coordinates, `RectClip`, and the delta callback of offsets.

**Kept on purpose**

- In rare cases a triangular hole that touches the edge of a polygon at a corner is filled, as in the original. This happened in 5 of 200,000 random inputs of crossing polygons.
- `RamerDouglasPeucker` leaves out the point before a repeated one, so a closed path shouldn't repeat its first point at the end.

## Tests

`dotnet test` runs everything. The test inputs in `tests/data` come from Clipper2. Two more checks use random input:

- The results of clipping, offsetting and the other path functions must match those of the original C++ version point for point. This needs the [C++ reference build](tests/oracle/README.md) and is skipped without it.
- Areas must match a separate calculation made with [NetTopologySuite](https://github.com/NetTopologySuite/NetTopologySuite) (BSD-3-Clause), which only the tests depend on.

`POLYKERF_RANDOM_SETS` (clipping), `POLYKERF_OFFSET_SETS` (offsetting), `POLYKERF_MINKOWSKI_SETS` (Minkowski sums and differences), `POLYKERF_AREA_SETS` (areas) and `POLYKERF_PARTS_SETS` (unions of the differences of convex parts) set how many random inputs are compared.

## License

[Boost Software License 1.0](LICENSE), the license of Clipper2. The copyright notices of the original source files are kept in the files derived from them.
