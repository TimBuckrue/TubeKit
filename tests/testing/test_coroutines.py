"""The self-test's coroutine stepper (src\\Testing\\Backend\\SelfTestCoroutines.cs), on RETUBED's .NET: a part that
throws is one failure and the suite goes on, and a part's finally block runs however the part ends: at its end, when
it throws, when the run times out and the stepper stops, and when the stepper itself is disposed, the innermost first.
The generated gun test's frame rate cap (SelfTestGuns.cs.txt, Pace and Unpace) counts on it.

    set TUBEKIT_RETUBED=<a RETUBED folder set up once>
    python tests\\testing\\test_coroutines.py
"""
import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _dotnet  # noqa: E402


@unittest.skipUnless(_dotnet.retubed(), "set TUBEKIT_RETUBED to a RETUBED folder (its .NET runs the driver)")
class CoroutinesTest(unittest.TestCase):
    def test_finally_blocks(self):
        out = _dotnet.run(os.path.join(_dotnet.HERE, "CoroutinesDriver.cs"), ["src/Testing/Backend/SelfTestCoroutines.cs"],
                          [], self)
        self.assertEqual(out.splitlines(), [
            "end: pace set, f 0, f 1, pace back, suite goes on",
            "throw: pace set, t 0, part failed broken, pace back, suite goes on",
            "timeout: pace set, f 0, f 1, f 2, pace back",
            "nested: outer set, inner set, f 0, f 1, inner back, outer back",
            "disposed: pace set, f 0, f 1, pace back",
        ])


if __name__ == "__main__":
    unittest.main()
