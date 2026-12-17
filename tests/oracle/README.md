# C++ reference build

The comparison tests run the same input through PolyKerf and through the original C++ Clipper2, which this folder builds as a shared library. It is used by the tests only.

You need CMake, a C++17 compiler and a Clipper2 checkout. From the repository root:

```
git clone https://github.com/PolyClipping/Clipper2 _ref/clipper2-cpp
cmake -S tests/oracle -B artifacts/oracle/build -DCMAKE_BUILD_TYPE=Release -DCLIPPER2_DIR=_ref/clipper2-cpp -DCMAKE_RUNTIME_OUTPUT_DIRECTORY_RELEASE=<absolute path>/artifacts/oracle/bin -DCMAKE_LIBRARY_OUTPUT_DIRECTORY_RELEASE=<absolute path>/artifacts/oracle/bin
cmake --build artifacts/oracle/build --config Release
```

On Windows, `tests/oracle/build.ps1` finds Visual Studio's CMake and does this for you. Without the library the comparison tests are reported as skipped, unless `POLYKERF_REQUIRE_ORACLE` is 1, as in the CI, and then a test fails.

The port follows Clipper2 commit `7f9b3ac6`, so compare against that commit.

Version 3.0 has no triangulation. One test compares PolyKerf's own with the last one Clipper2 had, commit `4be46556` of the archived AngusJohnson/Clipper2. To run it, check that out as `_ref/clipper2-old` and add `-DCLIPPER2_OLD_DIR=_ref/clipper2-old` to the first cmake command.
