"""Loop synthetic SCR readings through a local Redis server for the Unity membrane demo."""

import argparse
from itertools import cycle
import json
import time

from redis import Redis


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--port", type=int, default=16379)
    args = parser.parse_args()
    device = "DEMO-SCR"
    levels = (-0.8, -0.5, 0.2, 0.7, 1.2, 1.7, 2.0, 1.6, 0.8, 0.1, -0.3)

    with Redis(host="127.0.0.1", port=args.port, socket_timeout=3) as broker:
        broker.ping()
        for level in cycle(levels):
            payload = {"device": device, "timestamp": time.time(), "scr_frequency_z": level,
                       "hr_z": 0.0, "eda_z": 0.0, "temperature_roc_z": 0.0}
            broker.publish(f"device:{device}:physio_metrics", json.dumps(payload))
            time.sleep(1)


if __name__ == "__main__":
    try:
        main()
    except KeyboardInterrupt:
        pass
