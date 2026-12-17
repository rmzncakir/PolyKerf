# Builds the original C++ Clipper2 as a shared library for the comparison tests.
# Test use only: the PolyKerf library never loads it. See README.md in this folder.
cmake_minimum_required(VERSION 3.20)
project(clipper2_oracle LANGUAGES CXX)

set(CLIPPER2_DIR "" CACHE PATH "Root of a Clipper2 C++ checkout")
set(CLIPPER2_LIB "${CLIPPER2_DIR}/CPP/Clipper2Lib")

if(NOT EXISTS "${CLIPPER2_LIB}/src/clipper.engine.cpp")
  message(FATAL_ERROR "CLIPPER2_DIR must point at a Clipper2 checkout, e.g. -DCLIPPER2_DIR=_ref/clipper2-cpp")
endif()

add_library(clipper2_oracle SHARED
  oracle.cpp
  "${CLIPPER2_LIB}/src/clipper.engine.cpp"
  "${CLIPPER2_LIB}/src/clipper.offset.cpp"
  "${CLIPPER2_LIB}/src/clipper.rectclip.cpp")
target_include_directories(clipper2_oracle PRIVATE "${CLIPPER2_LIB}/include")
target_compile_features(clipper2_oracle PRIVATE cxx_std_17)
set_target_properties(clipper2_oracle PROPERTIES PREFIX "")

# C# never fuses a * b + c, so the reference must not either
if(CMAKE_CXX_COMPILER_ID MATCHES "GNU|Clang")
  target_compile_options(clipper2_oracle PRIVATE -ffp-contract=off)
elseif(MSVC)
  target_compile_options(clipper2_oracle PRIVATE /fp:precise)
endif()

# The triangulation comes from the last release that had it
set(CLIPPER2_OLD_DIR "" CACHE PATH "Root of a Clipper2 2.0 checkout, for the triangulation")
set(CLIPPER2_OLD_LIB "${CLIPPER2_OLD_DIR}/CPP/Clipper2Lib")

if(NOT EXISTS "${CLIPPER2_OLD_LIB}/src/clipper.triangulation.cpp")
  message(STATUS "CLIPPER2_OLD_DIR isn't set, so the triangulation isn't built")
  return()
endif()

add_library(clipper2_triangulation SHARED
  triangulation.cpp
  "${CLIPPER2_OLD_LIB}/src/clipper.engine.cpp"
  "${CLIPPER2_OLD_LIB}/src/clipper.offset.cpp"
  "${CLIPPER2_OLD_LIB}/src/clipper.rectclip.cpp")
target_include_directories(clipper2_triangulation PRIVATE "${CLIPPER2_OLD_LIB}/include" "${CLIPPER2_OLD_LIB}/src")
target_compile_features(clipper2_triangulation PRIVATE cxx_std_17)
set_target_properties(clipper2_triangulation PROPERTIES PREFIX "")

if(CMAKE_CXX_COMPILER_ID MATCHES "GNU|Clang")
  target_compile_options(clipper2_triangulation PRIVATE -ffp-contract=off)
elseif(MSVC)
  target_compile_options(clipper2_triangulation PRIVATE /fp:precise /EHa)
endif()
