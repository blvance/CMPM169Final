# CMPM169 Final

A Unity 2D top-down dungeon prototype. The level is generated from BSP chunks, and clicking a generated door opens a random image preview rather than loading another room.

## Run the project

1. Open the project in Unity 6.
2. Open `Assets/Scenes/SampleScene.unity`.
3. Press Play.
4. Move with **WASD** or the **arrow keys**; click a door to view an image.
5. Close the preview with its **X** button or press **Escape**. It stays open until dismissed.

## Image downloads

The runtime image pool uses the downloaded Pixabay images under `Assets/Resources/DoorImages/Pixabay/`. The Pixabay Editor tool is available at **Tools > Pixabay Door Image Fetcher** and requires a Pixabay API key. The key is stored in the local Unity Editor preferences, not in this project.

## Credits

### Pixabay photographs

Creator, image page, and license details are recorded alongside each category:

- [City night image credits](Assets/Resources/DoorImages/Pixabay/city_night/credits.txt)
- [Desert image credits](Assets/Resources/DoorImages/Pixabay/desert/credits.txt)
- [Forest image credits](Assets/Resources/DoorImages/Pixabay/forest/credits.txt)
- [Mountains image credits](Assets/Resources/DoorImages/Pixabay/mountains/credits.txt)
- [Ocean image credits](Assets/Resources/DoorImages/Pixabay/ocean/credits.txt)

The images are covered by the [Pixabay Content License](https://pixabay.com/service/license-summary/). Refer to the individual records above for each image's creator and source page.

### Wikimedia Commons photographs

Older Commons downloads are retained in `Assets/Resources/DoorImages/` but are not used by the current runtime image pool. Their source, creator, and license details remain in each category's `credits.txt`:

- [City night](Assets/Resources/DoorImages/city_night/credits.txt)
- [Desert](Assets/Resources/DoorImages/desert/credits.txt)
- [Forest](Assets/Resources/DoorImages/forest/credits.txt)
- [Mountains](Assets/Resources/DoorImages/mountains/credits.txt)
- [Ocean](Assets/Resources/DoorImages/ocean/credits.txt)

### Dungeon tileset

The interior tileset is from **Epic RPG World - Free House Interiors**, an imported Asset Store package stored under `Assets/RafaelMatos/`. Its original package terms apply.

Third-party assets retain their respective licenses; this README does not grant a license to redistribute them.
