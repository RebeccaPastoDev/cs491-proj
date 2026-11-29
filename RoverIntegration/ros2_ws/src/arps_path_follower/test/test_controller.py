"""ROS-free safety and navigation tests: python -m unittest discover -s test -v."""
import math
import unittest

from arps_path_follower.controller import (
    Config, PathFollower, State, Velocity, ZERO, wrap_angle,
    HARD_LINEAR_LIMIT_MPS, HARD_ANGULAR_LIMIT_RPS,
)


def armed(points=((1.0, 0.0),), pose=(0.0, 0.0, 0.0)):
    f = PathFollower()
    assert f.set_path(points)
    f.update_odom(*pose, now_s=0.0)
    assert f.authorize(0.0)
    return f


class TestFollower(unittest.TestCase):
    def test_zero_when_unconfigured(self):
        f = PathFollower()
        self.assertEqual(f.step(10.0), ZERO)
        self.assertEqual(f.state, State.IDLE)

    def test_no_motion_until_explicit_authorization(self):
        f = PathFollower()
        f.set_path([(1.0, 0.0)])
        f.update_odom(0.0, 0.0, 0.0, 0.0)
        self.assertEqual(f.step(0.0), ZERO)
        self.assertEqual(f.state, State.READY)
        self.assertTrue(f.authorize(0.0))
        self.assertGreater(f.step(0.0).linear_mps, 0)

    def test_authorization_rejected_without_odometry(self):
        f = PathFollower()
        self.assertTrue(f.set_path([(1, 0)]))
        self.assertFalse(f.authorize(0))
        self.assertEqual(f.step(0), ZERO)

    def test_authorization_rejected_with_stale_odometry(self):
        f = PathFollower()
        f.set_path([(1, 0)])
        f.update_odom(0, 0, 0, 0)
        self.assertFalse(f.authorize(2))
        self.assertEqual(f.step(2), ZERO)

    def test_straight_line(self):
        f = armed()
        cmd = f.step(0.0)
        self.assertGreater(cmd.linear_mps, 0.0)
        self.assertAlmostEqual(cmd.angular_rps, 0.0)
        self.assertLessEqual(cmd.linear_mps, HARD_LINEAR_LIMIT_MPS)

    def test_turn_in_place_then_forward(self):
        f = armed(points=[(0.0, 1.0)])
        cmd = f.step(0.0)
        self.assertEqual(cmd.linear_mps, 0.0)
        self.assertGreater(cmd.angular_rps, 0.0)
        f.update_odom(0, 0, math.pi / 2, 0.1)
        cmd = f.step(0.1)
        self.assertGreater(cmd.linear_mps, 0.0)

    def test_wrap_shortest_angle_across_pi(self):
        err = wrap_angle(math.radians(-179) - math.radians(179))
        self.assertAlmostEqual(math.degrees(err), 2, places=8)

    def test_direction_error_negative_turn(self):
        f = armed(points=[(0.0, -1.0)])
        self.assertLess(f.step(0.0).angular_rps, 0)

    def test_final_stop(self):
        f = armed(points=[(0.5, 0.0)])
        self.assertNotEqual(f.step(0), ZERO)
        f.update_odom(0.45, 0, 0, 0.1)
        self.assertEqual(f.step(0.1), ZERO)
        self.assertEqual(f.state, State.COMPLETED)
        self.assertFalse(f.authorized)
        self.assertEqual(f.step(0.2), ZERO)

    def test_repeated_waypoints_skipped(self):
        f = armed(points=[(0,0), (0,0), (0.8,0)])
        cmd = f.step(0)
        self.assertEqual(f.index, 2)
        self.assertGreater(cmd.linear_mps, 0)

    def test_cancel_stops_and_requires_new_path(self):
        f = armed()
        f.cancel()
        self.assertEqual(f.step(0.1), ZERO)
        self.assertEqual(f.state, State.CANCELLED)
        self.assertFalse(f.authorize(0.1))
        self.assertTrue(f.set_path([(0, 0.8)]))
        f.update_odom(0, 0, 0, 0.2)
        self.assertTrue(f.authorize(0.2))

    def test_stale_odom_stops_and_requires_fresh_read_and_reauth(self):
        f = armed()
        self.assertGreater(f.step(0.2).linear_mps, 0)
        self.assertEqual(f.step(1.1), ZERO)
        self.assertEqual(f.state, State.FAULT)
        self.assertFalse(f.authorize(1.1))
        f.update_odom(0.02, 0, 0, 1.2)
        self.assertEqual(f.step(1.2), ZERO)  # cannot silently resume
        self.assertTrue(f.authorize(1.2))
        self.assertGreater(f.step(1.2).linear_mps, 0)

    def test_invalid_empty_path_stops_current_motion(self):
        f = armed()
        self.assertFalse(f.set_path([]))
        self.assertEqual(f.state, State.FAULT)
        self.assertEqual(f.step(0.0), ZERO)
        self.assertFalse(f.authorize(0.0))

    def test_invalid_nan_waypoint_stops_current_motion(self):
        f = armed()
        self.assertFalse(f.set_path([(float('nan'), 1)]))
        self.assertEqual(f.step(0), ZERO)

    def test_frame_mismatch_stops(self):
        f = armed()
        self.assertFalse(f.set_path([(1, 2)], frame='unity_world'))
        self.assertEqual(f.step(0), ZERO)

    def test_replaced_path_requires_new_authorization(self):
        f = armed()
        self.assertTrue(f.set_path([(2, 0)]))
        self.assertEqual(f.step(0), ZERO)
        self.assertFalse(f.authorized)
        self.assertTrue(f.authorize(0))

    def test_invalid_odometry_stops(self):
        f = armed()
        f.update_odom(float('inf'), 0, 0, 0.1)
        self.assertEqual(f.state, State.FAULT)
        self.assertEqual(f.step(0.1), ZERO)
        f.update_odom(0, 0, 0, 0.2)
        self.assertTrue(f.authorize(0.2))

    def test_revoke_authorization_stops(self):
        f = armed()
        f.revoke_authorization()
        self.assertEqual(f.step(0), ZERO)
        self.assertFalse(f.authorize(0))  # requires newer odometry
        f.update_odom(0, 0, 0, 0.1)
        self.assertTrue(f.authorize(0.1))

    def test_velocity_limits(self):
        for dest in [(999, 0), (0, 999), (0, -999), (-999, 0)]:
            f = armed(points=[dest])
            cmd = f.step(0)
            self.assertLessEqual(abs(cmd.linear_mps), HARD_LINEAR_LIMIT_MPS)
            self.assertLessEqual(abs(cmd.angular_rps), HARD_ANGULAR_LIMIT_RPS)
            self.assertGreaterEqual(cmd.linear_mps, 0)

    def test_rejects_unsafe_config(self):
        with self.assertRaises(ValueError):
            Config(max_linear_mps=1.0)
        with self.assertRaises(ValueError):
            Config(max_angular_rps=0.4)
        with self.assertRaises(ValueError):
            Config(odometry_timeout_s=0)

    def test_limit_waypoints(self):
        f = PathFollower(Config(max_waypoints=2))
        self.assertFalse(f.set_path([(0,0),(1,0),(2,0)]))
        self.assertEqual(f.step(0), ZERO)

    def test_progress_snapshot(self):
        f = armed(points=[(1.0, 0.0)])
        f.step(0)
        data = f.snapshot()
        self.assertEqual(data['state'], 'ACTIVE')
        self.assertEqual(data['waypoint_index'], 0)
        self.assertEqual(data['waypoint_count'], 1)
        self.assertTrue(data['authorized'])

    def test_zero_after_nonmonotonic_timestamp(self):
        f = armed()
        f.update_odom(0, 0, 0, -1)
        self.assertEqual(f.state, State.FAULT)
        self.assertEqual(f.step(0), ZERO)

    def test_offline_full_route_end_to_end(self):
        from arps_path_follower.offline_demo import run_demo
        self.assertEqual(run_demo(), 0)


if __name__ == '__main__':
    unittest.main()
