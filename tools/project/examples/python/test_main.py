import unittest
from main import main


class TestMain(unittest.TestCase):
    def test_args(self):
        self.assertEqual(main(["a", "b"]), "a b")


if __name__ == "__main__":
    unittest.main()
