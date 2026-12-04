import unittest
from route_request import solve


class NickGraphTests(unittest.TestCase):
    def request(self):
        return dict(rows=2, columns=2, heights=[0]*4, walkable=[True]*4,
                    start=dict(row=0, column=0), goal=dict(row=1, column=1),
                    battery=100, spacing=5, speed=0.5, maxSlope=15,
                    edges=[dict(source=0, target=3, cost=40, distance=7.07, slope=0),
                           dict(source=0, target=1, cost=5, distance=5, slope=0),
                           dict(source=1, target=3, cost=5, distance=5, slope=0)])

    def test_nick_penalty_changes_original_energy_choice(self):
        result = solve(self.request())
        self.assertTrue(result['feasible'])
        self.assertEqual([(p['row'], p['column']) for p in result['waypoints']], [(0, 0), (0, 1), (1, 1)])
        self.assertAlmostEqual(result['nickCost'], 10)
        self.assertAlmostEqual(sum(result['segmentEnergyWh']), result['energyWh'])

    def test_direct_diagonal_uses_real_distance(self):
        request = self.request()
        request['edges'][0]['cost'] = 7.07
        result = solve(request)
        self.assertEqual(len(result['waypoints']), 2)
        self.assertAlmostEqual(result['nickCost'], 7.07)
        self.assertAlmostEqual(result['energyWh'], (0.05 + 5 / .5 / 3600) * 7.07)

    def test_battery_refusal_uses_physical_energy(self):
        request = self.request()
        request['battery'] = .01
        result = solve(request)
        self.assertFalse(result['feasible'])
        self.assertEqual(result['reason'], 'insufficient_battery')

    def test_missing_cell_cannot_be_used(self):
        request = self.request()
        request['walkable'][1] = False
        with self.assertRaises(ValueError):
            solve(request)

    def test_steep_and_nonlocal_edges_rejected(self):
        request = self.request()
        request['edges'][0]['slope'] = 16
        with self.assertRaises(ValueError): solve(request)

    def test_empty_graph_has_no_path(self):
        request = self.request()
        request['edges'] = []
        self.assertEqual(solve(request)['reason'], 'no_path')
