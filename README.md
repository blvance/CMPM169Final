# CMPM169 Final

A Unity 2D top-down dungeon prototype. The level is generated from BSP chunks, with each chunk's rooms connected to its outer ring at two separate points by default to reduce backtracking. Adjust **Ring Connections Per Chunk** on `BspChunkDungeonGenerator` to change this. Clicking a door opens its assigned image and a grammar-generated poem rather than loading another room. The poem grammar now varies in length and imagery while each door ID still selects the same poem every time.

## Run the project

1. Open the project in Unity 6.
2. Open `Assets/Scenes/SampleScene.unity`.
3. Press Play.
4. Move with **WASD** or the **arrow keys**; click a door to view its image and poem.
5. Close the preview with its **X** button or press **Escape**. It stays open until dismissed.

## Wall collision and door clicks

To make the generated dungeon walls block clicks:

1. Add a **Tilemap Collider 2D** to the GameObject holding the generated dungeon Tilemap (not to the generator).
2. Keep wall tiles collidable and floor tiles non-collidable. The generated door tile assets have their collider type set to **None**, so they remain clickable and do not leave collision on the door cells.
3. Assign the Tilemap GameObject to a layer containing the wall colliders. `BspChunkDungeonGenerator` uses that layer automatically when **Wall Click Blocker Layers** is empty; selecting the layer in the mask is also supported.
4. For scene doors using `ClickableDoor`, set the same layer mask. Keep the door GameObject itself off the WallBlocker layer.

Generated doors can only be opened within the **Door Interaction Radius** of the assigned player and with a clear path through the wall-collider layer. The preview closes when the player leaves that radius. Scene doors have a separate **Interaction Radius** and need their **Player** reference assigned. Door tiles are passable to physics; if doors should also stop player movement, use separate door colliders on a non-blocker layer.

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

rando assets
https://erisesra.itch.io/character-templates-pack  
https://polar-34.itch.io/pixel-art-sky-backgrounds
