// Clipper2's last release with triangulation, which version 3.0 left out. It's a library of its own, because both versions
// use the same names.
#include <algorithm>
#include <exception>

// equal items keep their order, so that the result doesn't depend on the compiler's sort
#define sort stable_sort
#include "clipper.triangulation.cpp"
#undef sort
#include "clipper2/clipper.export.h"

// Returns the result code, or -1 if the original failed in a way that it doesn't handle. MSVC's /EHa also catches the use
// of a null pointer. The original can loop for ever, so the caller has to know that it won't.
EXTERN_DLL_EXPORT int TriangulatePaths64(const Clipper2Lib::CPaths64 paths, uint8_t use_delaunay,
  Clipper2Lib::CPaths64& solution)
{
  using namespace Clipper2Lib;

  try
  {
    Paths64 result;
    const TriangulateResult code = Triangulate(ConvertCPathsToPathsT(paths), result, use_delaunay != 0);
    solution = CreateCPathsFromPathsT(result);
    return static_cast<int>(code);
  }
  catch (...)
  {
    return -1;
  }
}

EXTERN_DLL_EXPORT void DisposeTriangles(Clipper2Lib::CPaths64& paths)
{
  delete[] paths;
  paths = nullptr;
}
