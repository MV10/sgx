# sgx

A simple multi-monitor or tiled-window slideshow program for events or parties.

Runs on Windows or Linux. No install necessary, unarchive it and run sgx directly.

Note: display-area positioning (X,Y) is only reliable on X11 (Windows is also
fine). Wayland has not been tested and does not support arbitrary window
positioning; results there may vary with your compositor.

Features:
* Up to 10 display areas, either full-screen or defined regions
* Automatic or manual advance
* Synchronized or staggered auto advance
* Highlight list shown more often, or exclusively
* Multiple randomization options

The Content list is always required. The Highlight list is optional.

Keys to control the presentation are shown on the playlist setup window. The mouse left/right buttons and the mouse wheel can also be used to advance a given display area.

Saved files are plain-text and can be edited outside the application. Saving a file also generates explanatory comments in the file. Note that a saved file will NOT retain any edits you made (comments, or commented-out lines), the file is completely generated from scratch when it is saved. There is no UNC-style network support at this time, remote paths must be mounted.

The program supports JPG, PNG, GIF, BMP, and WEBP files.

Pull-requests are welcome.

![image](https://github.com/MV10/sgx/blob/master/screenshot.jpg)
