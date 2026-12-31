meshoptimizer (MIT), https://github.com/zeux/meshoptimizer, commit f098fa6.
Editor only: simplifies the mountain mesh while the scene is being built.

Linux build of `Editor/libmeshoptimizer.so`, run in the repository's `src` folder:

    g++ -O2 -DNDEBUG -shared -fPIC -fno-math-errno -fno-exceptions -fno-rtti \
        -static-libgcc -static-libstdc++ -s \
        allocator.cpp simplifier.cpp vcacheoptimizer.cpp -o libmeshoptimizer.so
