"""Run a self-contained simulation with only Python 3.10+ (no ROS needed)."""
import math
from .controller import PathFollower, State


def run_demo():
    follower = PathFollower()
    points = [(0., 0.), (0.6, 0.), (0.6, 0.5), (1.2, 0.5)]
    assert follower.set_path(points)
    x = y = heading = clock = 0.0
    dt = 0.05
    follower.update_odom(x, y, heading, clock)
    assert follower.authorize(clock)
    last_index = -1
    for tick in range(3000):
        follower.update_odom(x, y, heading, clock)
        command = follower.step(clock)
        if follower.index != last_index:
            print('t=%5.1fs  waypoint=%d/%d  pos=(%.3f, %.3f)'
                  % (clock, follower.index, len(points), x, y))
            last_index = follower.index
        if follower.state == State.COMPLETED:
            print('SUCCESS: terminal velocity is zero; simulated mission completed.')
            print('Final pose: (%.3f, %.3f), heading %.1f deg'
                  % (x, y, math.degrees(heading)))
            return 0
        if follower.state == State.FAULT:
            print('FAILED:', follower.reason)
            return 1
        heading += command.angular_rps * dt
        x += command.linear_mps * math.cos(heading) * dt
        y += command.linear_mps * math.sin(heading) * dt
        clock += dt
    print('FAILED: timed out before reaching final waypoint')
    return 1


def main():
    raise SystemExit(run_demo())


if __name__ == '__main__':
    main()
