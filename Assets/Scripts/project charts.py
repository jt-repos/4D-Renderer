import matplotlib.pyplot as plt
import numpy as np
import csv
from matplotlib.ticker import ScalarFormatter

# Define the file path (replace with your actual CSV file path)
formatter = ScalarFormatter(useMathText=True, useOffset=False)
file_path = "C:/Unity Projects/My project/Assets/Scripts/frame_data.csv"
font = {'family' : 'Arial',
        'size'   : 16}

plt.rc('font', **font)
fig = plt.figure()
fig.set_size_inches((11, 8.5), forward=False)
ax = fig.add_subplot(1, 1, 1)

# Initialize empty lists
data = {}

# Read data from CSV file
with open(file_path, 'r') as csvfile:
    reader = csv.reader(csvfile)
    for row in reader:
        # Convert each row element to integer and create a list
        name = row[0]
        values = [float(element) for element in row[1:]]
        # Append the integer list to data_rows
        data[name] = values

plt.gca().xaxis.set_major_formatter(formatter)
plt.gca().yaxis.set_major_formatter(formatter)
# Create the line plot

#edge length
# phi = (1 + 5 ** 0.5) / 2
# name = "lengths.png"
# data["avgEdge"] = [(data["max"][i] - data["min"][i]) / 2 for i in range(0, len(data["min"]))]
# data["expEdge"] = [np.pi**2/value for value in data["vertices"]]
# data["l"] = [1/(phi*n*2) for n in range(1,6)]
# data["v"] = [120, 840, 6480, 51360, 409920]
# plt.fill(np.append(data["vertices"], data["vertices"][::-1]), np.append(data["min"], data["max"][::-1]), label="Edge Length Range", color='moccasin')
# plt.plot(data["vertices"], data["avgEdge"], label="Average Edge Length", color="darkorange")
# plt.plot(data["v"], data["l"], label="Expected Edge Length", color="limegreen")
# # plt.plot(data["vertices"], data["avg"], label="Average Length Between any 2 Vertices", color="red")
# plt.xlabel("Number of Vertices", labelpad=10)  # Adjust label if columns represent something else
# plt.ylabel("Edge Length to Diameter Ratio", labelpad=10)
# ax.set_xlim(120, max(data["vertices"]))
# ax.set_ylim(0, max(data["l"]))
# plt.title("Visualisation of Expected and Actual Edge Length Distribution \n Across 4-Polytopes with Varying Vertex Counts", pad=10)
# ax.set_xlim(120, max(data["vertices"]))
# ax.set_ylim(0, max(data["l"]))

#edge count
# name = "edges.png"
# expected_edges = [value*6 for value in data["vertices"]]
# plt.plot(data["vertices"], data["edges"], label="Actual Number of Edges", color="orange")
# plt.plot(data["vertices"], expected_edges, label="Expected Number of Edges", color="green")
# plt.xlabel("Number of Vertices of the 4-Polytope", labelpad=10)  # Adjust label if columns represent something else
# plt.ylabel("Number of Edges of the 4-Polytope", labelpad=10)
# plt.title("Analysis of the Number of Vertices and Edges Generated\n in the Procedural Method", pad=10)
# ax.set_xlim(120, max(data["vertices"])) fix if used
# ax.set_ylim(0, max(data["l"]))

#frame time
# name = "frame.png"
x = sorted(data["vertexCount"])
window_size = 10  # Adjust window size for the running mean calculation

# Calculate running means for each time series
y1_mean = [sum(data["transformTimes"][i:i+window_size]) / min(len(data["transformTimes"]), window_size) for i in range(len(data["vertexCount"]))]
y2_mean = [sum(data["intersectionTimes"][i:i+window_size]) / min(len(data["intersectionTimes"]), window_size) for i in range(len(data["vertexCount"]))]
y3_mean = [sum(data["meshTimes"][i:i+window_size]) / min(len(data["meshTimes"]), window_size) for i in range(len(data["vertexCount"]))]
y4_mean = [sum(data["hullTimes"][i:i+window_size]) / min(len(data["hullTimes"]), window_size) for i in range(len(data["vertexCount"]))]

# Calculate other stacked areas as before (assuming y5 represents remaining time)

y1 = [y for _, y in sorted(zip(data["vertexCount"], data["transformTimes"]))]
y2 = [y for _, y in sorted(zip(data["vertexCount"], data["intersectionTimes"]))]
y3 = [y for _, y in sorted(zip(data["vertexCount"], data["meshTimes"]))]
y4 = [y for _, y in sorted(zip(data["vertexCount"], data["hullTimes"]))]
y5 = [y for _, y in sorted(zip(data["vertexCount"], data["frameTimes"]))]
y5 = [y5-y4-y3-y2-y1 for y1, y2, y3, y4, y5 in zip(data["transformTimes"], data["intersectionTimes"], data["meshTimes"], data["hullTimes"], data["frameTimes"])]
plt.stackplot(x, y1, y2, y3, y4, y5, 
              labels=["Vertex Transform", "Intersection Calculation", "Mesh Building", "Convex Hull", "Other"], 
              colors=["darkorange", "gold", "mediumaquamarine", "royalblue", "lightgrey"])
y5 = [y5-y4-y3-y2-y1 for y1, y2, y3, y4, y5 in zip(data["transformTimes"], data["intersectionTimes"], data["meshTimes"], data["hullTimes"], data["frameTimes"])]
y_means = [y1_mean, y2_mean, y3_mean, y4_mean, y5]  # List of running means for all areas

# Stack plot with running means
# y_means = [y1_mean, y2_mean, y3_mean, y4_mean, y5]  # List of running means for all areas
# plt.stackplot(x, *y_means, 
#              labels=["Vertex Transform (Mean)", "Intersection Calculation (Mean)", 
#                       "Mesh Building (Mean)", "Convex Hull (Mean)", "Other"], 
#              colors=["darkorange", "gold", "mediumaquamarine", "royalblue", "lightgrey"])
plt.plot([min(data["vertexCount"]), max(data["vertexCount"])], [1000/12, 1000/12], label="12 FPS cutoff", color="orangered", linestyle='dashed')
plt.plot([min(data["vertexCount"]), max(data["vertexCount"])], [1000/30, 1000/30], label="30 FPS cutoff", color="black", linestyle='dashed')
plt.xlabel("Number of Vertices of the Cross-Section", labelpad=10)  # Adjust label if columns represent something else
plt.ylabel("Time taken in milliseconds (ms)", labelpad=10)
plt.title("Visualization of Individual Process Durations in a Rendering Update \n(4-Polytope with 10000 Vertices)", pad=10)
ax.set_xlim(min(data["vertexCount"]), max(data["vertexCount"]))
ax.set_ylim(0, max(data["frameTimes"]))
# print(len(y1))

# Add labels and title
plt.grid(True)  # Add line grids (both x and y)
# And a corresponding grid
ax.grid(which='both')
ax.grid(which='minor', alpha=0.2)
ax.grid(which='major', alpha=0.5)
plt.locator_params(axis='both', nbins=10)

plt.legend(loc='upper left')

# Add legend

# Show the plot

fig.savefig(name, dpi=500)
plt.show()
