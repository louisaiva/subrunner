from pathlib import Path
import re
import sys, os
import matplotlib.pyplot as plt
import numpy as np
from datetime import datetime
from matplotlib.collections import LineCollection
from matplotlib.colors import Normalize
        
#### MAIN METHODS    
WORLD = ""
def main(log_path = ""):
    global WORLD
    
    print("\n\n######### Selected file : " + log_path)
    WORLD = Path(log_path).resolve().parent.name
    print("######### Analyzing log file of world : " + WORLD)
    with open(log_path, 'r') as log_file_test :
        lines = [line.rstrip() for line in log_file_test]
        analyze_fps(lines)
        analyze_journey(lines)
    
    
def date_time(time_str):
    try:
        timestamp = datetime.strptime(
            time_str,
            "%d/%m/%Y %H:%M:%S"
        )
        return timestamp
    except ValueError:
        print(f"[ERROR] Invalid time format: {time_str}")
        return None

FPS_SEPARATOR = "] FPS : "
def analyze_fps(log):
    
    print("\n\n######### Analyzing FPS")
    timestamps = []
    fps_values = []
    
    # we check line per line and gather the fps based on the format "] FPS : "
    line_index = -1
    for line in log:
        line_index += 1
        
        if FPS_SEPARATOR not in line:
            continue
        
        # we gather the fps
        fps = line.split(FPS_SEPARATOR)
        if (len(fps) != 2) :
            continue
        
        parsed_fps = fps[1].replace(",",".")
        
        fps_float = 0.0
        try:
            fps_float = float(parsed_fps)
        except:
            continue
        
        # line_time =  # todo : we will use this key to trace proper time, it is currently in format "29/09/2026 23:48:46"
        fps_values.append(fps_float)
        timestamps.append(date_time(fps[0][1:]))
        # print("New entry : " + key + " > " + str(fps_float))
    
    
    # analyse session time
    session_seconds = (timestamps[-1] - timestamps[0]).total_seconds()
    print(f"Session duration: {session_seconds:.2f} seconds")
    first_timestamp = timestamps[0]
    
    # Convert datetime values to seconds since the first sample
    x = np.array([
        (timestamp - first_timestamp).total_seconds()
        for timestamp in timestamps
    ])
    
    # now we have all fps of the log file, we can trace a graph
    y = np.array(fps_values)
    
    
    print(f"Average FPS: {np.mean(y):.2f}")
    print(f"Median FPS: {np.median(y):.2f}")
    print(f"Lowest FPS: {np.min(y):.2f}")
    print(f"Highest FPS: {np.max(y):.2f}")

    fig, ax = plt.subplots()
    ax.plot(x,y)
    
    ax.set(
        xlabel="Time since session start (s)",
        ylabel="FPS (frames/sec)",
        title="FPS of log session for world : " + WORLD
    )
    ax.grid(True)
    plt.show()

def analyze_journey(log):
    print("\n\n######### Analyzing player journey")

    positions = []
    timestamps = []

    position_pattern = re.compile(
        r"position\s*:\s*\(\s*"
        r"(-?\d+(?:\.\d+)?)\s*,\s*"
        r"(-?\d+(?:\.\d+)?)\s*,\s*"
        r"-?\d+(?:\.\d+)?\s*\)"
    )

    timestamp_pattern = re.compile(r"^\[([^\]]+)\]")

    for line in log:
        position_match = position_pattern.search(line)
        timestamp_match = timestamp_pattern.search(line)

        if position_match is None or timestamp_match is None:
            continue

        timestamp = date_time(timestamp_match.group(1))

        if timestamp is None:
            continue

        x_position = float(position_match.group(1))
        y_position = float(position_match.group(2))

        positions.append((x_position, y_position))
        timestamps.append(timestamp)

    if len(positions) < 2:
        print("Not enough player positions found")
        return

    points = np.array(positions)

    first_timestamp = timestamps[0]
    elapsed_seconds = np.array([
        (timestamp - first_timestamp).total_seconds()
        for timestamp in timestamps
    ])

    segments = np.stack(
        [points[:-1], points[1:]],
        axis=1
    )

    normalizer = Normalize(
        vmin=elapsed_seconds[0],
        vmax=max(elapsed_seconds[-1], 1)
    )

    journey_line = LineCollection(
        segments,
        cmap="viridis",
        norm=normalizer,
        linewidth=1.5
    )

    # Color each segment according to when that segment was travelled
    journey_line.set_array(elapsed_seconds[1:])

    fig, ax = plt.subplots()
    ax.add_collection(journey_line)

    ax.scatter(
        points[0, 0],
        points[0, 1],
        color="green",
        label="Start",
        zorder=3
    )

    ax.scatter(
        points[-1, 0],
        points[-1, 1],
        color="red",
        label="End",
        zorder=3
    )

    colorbar = fig.colorbar(journey_line, ax=ax)
    colorbar.set_label("Elapsed time (seconds)")

    ax.set(
        xlabel="X position",
        ylabel="Y position",
        title="Player journey in " + WORLD
    )

    ax.set_aspect("equal", adjustable="box")
    ax.autoscale()
    ax.grid(True)
    ax.legend()

    plt.show()

    
    
    
#### ENTRY POINT OF THE SCRIPT

log_path = ""

while (log_path == "") :
    
    # case n°1 : we already pass the log file to analyse in the args
    if len(sys.argv) == 2 :
        log_path = sys.argv[1]    
    else :
        import tkinter as tk
        from tkinter import filedialog
        root = tk.Tk()
        root.withdraw()
        log_path = filedialog.askopenfilename()
        
    if log_path == "":
        print("[ERROR] No log or wrong log file selected. Please try again")
        continue

    if not os.path.exists(log_path) :
        print("[ERROR] The selected file does not exist. Please try again")
        log_path = ""
        continue

# here we should have a log file path !
main(log_path)
    