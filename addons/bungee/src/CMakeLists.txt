# Builds the BungeeEngineNode GDExtension for Linux and Windows.
#
# The addon originally shipped a closed-source prebuilt Windows library, which corrupted
# the heap when Godot unloaded it on exit. This project recreates the same native class on
# top of the open-source Bungee library for both platforms. Windows is cross-compiled with
# MinGW-w64 (mingw-w64-x86_64.cmake). See README.md next to this file.

cmake_minimum_required(VERSION 3.30)
project(bungee_engine LANGUAGES C CXX)

include(FetchContent)

# Everything is linked statically into one shared library, so it must all be PIC.
set(CMAKE_POSITION_INDEPENDENT_CODE ON)

if(NOT CMAKE_BUILD_TYPE)
    set(CMAKE_BUILD_TYPE Release)
endif()

# godot-cpp only picks its default API version when it is the top-level project.
if(NOT GODOTCPP_API_VERSION)
    set(GODOTCPP_API_VERSION "4.7" CACHE STRING "Godot extension API version" FORCE)
endif()
set(GODOTCPP_TARGET "template_release" CACHE STRING "godot-cpp build target")
FetchContent_Declare(
    godot-cpp
    GIT_REPOSITORY https://github.com/godotengine/godot-cpp.git
    GIT_TAG 507ed9d840c01a3c5b2a39af8bb4000bfac30bf5 # 10.0.0-stable
    GIT_SHALLOW FALSE
)

# Bungee builds a static library when the shared one is switched off.
set(BUNGEE_BUILD_SHARED_LIBRARY OFF CACHE BOOL "" FORCE)
FetchContent_Declare(
    bungee
    GIT_REPOSITORY https://github.com/bungee-audio-stretch/bungee.git
    GIT_TAG 61f52bf34be577d189d388772ddfa3696dee77d8
    GIT_SUBMODULES_RECURSE TRUE
    EXCLUDE_FROM_ALL
)

FetchContent_MakeAvailable(godot-cpp bungee)

add_library(bungee_engine SHARED
    register_types.cpp
    register_types.h
    bungee_engine_node.cpp
    bungee_engine_node.h
)

target_include_directories(bungee_engine PRIVATE ${bungee_SOURCE_DIR})
target_link_libraries(bungee_engine PRIVATE godot-cpp bungee_library)
target_compile_features(bungee_engine PRIVATE cxx_std_20)

set(BUNGEE_ENGINE_OUTPUT_DIR "${CMAKE_CURRENT_SOURCE_DIR}/../bin")
set_target_properties(bungee_engine PROPERTIES
    CXX_VISIBILITY_PRESET hidden
    VISIBILITY_INLINES_HIDDEN ON
)

if(WIN32)
    # Keep the DLL self-contained: libstdc++, libgcc and winpthreads are linked in, so
    # it only needs the DLLs every Windows install has.
    target_link_options(bungee_engine PRIVATE -static)
    set_target_properties(bungee_engine PROPERTIES
        PREFIX ""
        OUTPUT_NAME "bungee_engine.windows.x86_64"
        # A DLL is a runtime artifact; skip the import library.
        RUNTIME_OUTPUT_DIRECTORY "$<1:${BUNGEE_ENGINE_OUTPUT_DIR}>"
        ARCHIVE_OUTPUT_DIRECTORY "$<1:${CMAKE_CURRENT_BINARY_DIR}>"
    )
else()
    # Keep the library self-contained: the C++ runtime is linked in, so only glibc is
    # needed on the player's machine.
    target_link_options(bungee_engine PRIVATE -static-libstdc++ -static-libgcc -Wl,--exclude-libs,ALL)
    set_target_properties(bungee_engine PROPERTIES
        PREFIX "lib"
        OUTPUT_NAME "bungee_engine.linux.x86_64"
        LIBRARY_OUTPUT_DIRECTORY "$<1:${BUNGEE_ENGINE_OUTPUT_DIR}>"
    )
endif()
