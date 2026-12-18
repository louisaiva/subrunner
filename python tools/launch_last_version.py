import os

# go through all directories inside the current folder and find the highest version launchable
# needs to be in your builds folder with multiple builds folder named like this
# 1.5.4a
# 1.2.0
# 1.4.3etc.profiler
# etc


# FLAGS
LOG_EXTENDED = False


build_dir = os.path.dirname(os.path.realpath(__file__))

highest_major = 0
highest_minor = 0
highest_patch = 0
highest_build_letter = 'a'
path_to_version = ""
for folder in os.listdir(build_dir):
    
    full_folder = build_dir + "\\" + folder
    
    # check if this is a file we skip it
    if not os.path.isdir(full_folder):
        # print(full_folder + "is not dir")
        continue
    
    # get the version by removing prototype
    version = folder.split("-")[0]
    
    # then we get the 3 numbers & convert them to int
    numbers = version.split(".")
    if len(numbers) < 3:
        print("skipping version " + str(folder) + " because it needs at least 2 dot (.)")
        continue
    
    major = int(numbers[0])
    minor = int(numbers[1])
    proto,patch = '',0
    try:
        patch = int(numbers[2])
    except:
        
        string_patch = ""
        consecutive = True
        for letter in ".".join(numbers[2:]):
            if consecutive and letter.isdigit():
                string_patch += letter
                continue
            proto += letter
            consecutive = False
        patch = int(string_patch)
    
    if LOG_EXTENDED:
        print("checking version extended : [MAJOR : " + str(major) + "]   .   [MINOR : " + str(minor) + "]   .   [PATCH : " + str(patch) + "][PROTOTYPE : " + str(proto) + "]")
    else:
        print("checking version " + str(major) + "." + str(minor) + "." + str(patch) + str(proto))
    
    # now we compare the versions
    if major < highest_major:
        continue
    if major == highest_major:
        if minor < highest_minor:
            continue
        
        if minor == highest_minor:
            if patch < highest_patch:
                continue
            
            if patch == highest_patch:
                if proto < highest_build_letter:
                    continue
    
    if not os.path.exists(f"{full_folder}/subrunner.exe"):
        continue

    highest_major = major
    highest_minor = minor
    highest_patch = patch
    highest_build_letter = proto
    path_to_version = full_folder

version_str = f"{highest_major}.{highest_minor}.{highest_patch}{highest_build_letter}"
print(f"Launching version {version_str} from {path_to_version}")

# Launch the version
os.system(f'start "" "{path_to_version}/subrunner.exe"')