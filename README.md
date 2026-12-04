# LunarRoverUI
A UI for viewing and managing autonomous lunar rovers. This UI is created by a team of Rutgers students, the Lunar project is in collaboration with students from Rowan.

## Unity rover demonstration

See [JACK FINAL setup](COMBINED_ASTAR_DEMO.md) for a fresh checkout, the Water Tank round trip, and the merged autonomous rover scene.

## Qt interface setup

### prerequisites
- Qt framework
- C++ compiler (I am using GCC)

### building
1. navigate to the `Qt-ROS2-Framework` directory
2. run: `mkdir build && cd build`
3. run: `cmake .. && make`
4. the executable will be created in the build directory

### running
1. navigate to the build directory
2. run: `./LunarRoverUI`
