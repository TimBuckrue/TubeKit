"""python -m tkfake [fake_converter.py's arguments]: the module-run form of the made-up converter, for TubeKit's Tasks
test. It is found because tk_run.py puts the mod's folder first on the path."""
import os
import runpy

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
runpy.run_path(os.path.join(HERE, "tools", "fake_converter.py"), run_name="__main__")
