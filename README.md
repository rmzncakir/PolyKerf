# PolyKerf

Polygon clipping (union, difference, intersection), offsetting and triangulation for .NET.

**Status: early work, nothing to use yet.**

PolyKerf is a C# port of [Clipper2](https://github.com/PolyClipping/Clipper2), whose own C# version is no longer maintained. It is a separate project and is not affiliated with Clipper2 or its authors.

## Tests

`dotnet test` runs everything. The test inputs in `tests/data` come from Clipper2. Two more checks use random input:

- The results of clipping and offsetting must match those of the original C++ version point for point. This needs the [C++ reference build](tests/oracle/README.md) and is skipped without it.
- Areas must match a separate calculation made with [NetTopologySuite](https://github.com/NetTopologySuite/NetTopologySuite) (BSD-3-Clause), which only the tests depend on.

`POLYKERF_RANDOM_SETS` (clipping), `POLYKERF_OFFSET_SETS` (offsetting) and `POLYKERF_AREA_SETS` (areas) set how many random inputs are compared.

## License

[Boost Software License 1.0](LICENSE), the license of Clipper2. The copyright notices of the original source files are kept in the files derived from them.
