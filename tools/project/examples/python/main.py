import sys


def main(args):
    return " ".join(args) or "项目已就绪"


if __name__ == "__main__":
    print(main(sys.argv[1:]))
