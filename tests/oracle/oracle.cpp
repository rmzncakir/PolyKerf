#include "clipper2/clipper.h"

// The exported functions are defined in Clipper2's own export header. One of them shares its name with a class, so this
// has to come last.
#include "clipper2/clipper.export.h"

// Clipper2's own export takes a single group of paths and doesn't say whether the offset failed.
// groups holds a path count, a join type and an end type for each group, whose paths follow each other in paths.
// Returns the error code.
EXTERN_DLL_EXPORT int OffsetGroups64(const Clipper2Lib::CPaths64 paths, const int64_t* groups, int64_t group_count,
  double delta, double miter_limit, double arc_tolerance, uint8_t preserve_collinear, uint8_t reverse_solution,
  Clipper2Lib::CPaths64& solution)
{
  using namespace Clipper2Lib;
  const Paths64 all = ConvertCPathsToPathsT(paths);
  ClipperOffset offset(miter_limit, arc_tolerance, preserve_collinear != 0, reverse_solution != 0);
  auto first = all.cbegin();

  for (int64_t i = 0; i < group_count; ++i, groups += 3)
  {
    offset.AddPaths(Paths64(first, first + groups[0]), JoinType(groups[1]), EndType(groups[2]));
    first += groups[0];
  }

  Paths64 result;
  offset.Execute(delta, result);
  solution = CreateCPathsFromPathsT(result);
  return offset.ErrorCode();
}

// The header functions that need no clipping, which Clipper2 doesn't export. bounds receives left, top, right, bottom.
template <typename T>
static void Measure(T* paths, double* area, T* bounds)
{
  using namespace Clipper2Lib;
  const Paths<T> all = ConvertCPathsToPathsT(paths);
  const Rect<T> rect = GetBounds(all);
  *area = Area(all);
  bounds[0] = rect.left;
  bounds[1] = rect.top;
  bounds[2] = rect.right;
  bounds[3] = rect.bottom;
}

EXTERN_DLL_EXPORT void Measure64(const Clipper2Lib::CPaths64 paths, double* area, int64_t* bounds)
{
  Measure<int64_t>(paths, area, bounds);
}

EXTERN_DLL_EXPORT void MeasureD(const Clipper2Lib::CPathsD paths, double* area, double* bounds)
{
  Measure<double>(paths, area, bounds);
}

EXTERN_DLL_EXPORT void Simplify64(const Clipper2Lib::CPaths64 paths, double epsilon, Clipper2Lib::CPaths64& solution)
{
  using namespace Clipper2Lib;
  solution = CreateCPathsFromPathsT(RamerDouglasPeucker(ConvertCPathsToPathsT(paths), epsilon));
}

EXTERN_DLL_EXPORT void SimplifyD(const Clipper2Lib::CPathsD paths, double epsilon, Clipper2Lib::CPathsD& solution)
{
  using namespace Clipper2Lib;
  solution = CreateCPathsDFromPathsD(RamerDouglasPeucker(ConvertCPathsToPathsT(paths), epsilon));
}

EXTERN_DLL_EXPORT void Translate64(const Clipper2Lib::CPaths64 paths, int64_t dx, int64_t dy,
  Clipper2Lib::CPaths64& solution)
{
  using namespace Clipper2Lib;
  solution = CreateCPathsFromPathsT(TranslatePaths(ConvertCPathsToPathsT(paths), dx, dy));
}

EXTERN_DLL_EXPORT void TranslateD(const Clipper2Lib::CPathsD paths, double dx, double dy, Clipper2Lib::CPathsD& solution)
{
  using namespace Clipper2Lib;
  solution = CreateCPathsDFromPathsD(TranslatePaths(ConvertCPathsToPathsT(paths), dx, dy));
}
