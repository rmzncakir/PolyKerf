// The exported functions are defined in Clipper2's own export header.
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
