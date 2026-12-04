# SCR membrane comparison

The membrane is a separate view in the RayNeo scene. The **left** shows a scripted ripple. The **right** shows motion generated ahead of time by PIA. Both react to the same skin conductance response (SCR) frequency reading. Unity reads `scr_frequency_z` from the selected sensor, changes the outline continuously and plays both accents together at the selected threshold.

## Run it in the Unity Editor

1. Use Unity **2022.3.36f1** and open [the RayNeo scene](Assets/Scenes/ampPortable_xrGlassesDemo.unity).
2. Start a local Redis server on port **16379** before entering Play mode. If needed, start it in a separate terminal with `redis-server --bind 127.0.0.1 --port 16379`. Run the [synthetic replay](Tools/replay_membrane_demo.py) in a Python environment with the `redis` package:

   ```powershell
   python -m pip install redis
   python Tools/replay_membrane_demo.py
   ```

3. Enter Play mode and choose **AMPLIFY → Connect to Local SCR Replay**. The command fills in `127.0.0.1:16379` in the viewer’s regular connection form and submits it. For another broker, use the regular connection settings. Click inside Game view to cycle through the visualisations until **Scripted Ripple** and **PIA-Generated Motion** appear side by side. The membrane is the fifth view in this scene.
4. With Game view focused, press **1** for an accent above zero or **2** for one above `+1.5 z`. Wait for the next rise. With the synthetic replay, the accents start at `+0.200` and `+1.700` respectively. The HUD shows the last trigger value. The keyboard shortcuts and HUD are Editor controls.

## Add it to another scene or menu

1. Put the [ScrMembraneComparison prefab](Assets/Prefabs/ScrMembraneComparison.prefab) under the same parent as `ImageBoardParent`. Match the image board root’s Transform to place the view at the same distance. The prefab already contains its board renderer, shader and motion texture.
2. On the prefab instance, assign **Sensor Stream** in **Score Board Scr Motion** to the existing `SensorStreamCoordinator` on `AppRoot`. If that scene creates the coordinator at runtime, add the component to `AppRoot` in the Inspector so the prefab can reference it. The app’s bootstrapper configures that same component.
3. Append the prefab instance to **Visualization Roots** on `InteractionManager` → `RayNeoTempleVisualizationToggle`. Leave **Start Index** pointing to the existing default view. This adds the membrane to the right-temple tap cycle.
4. For a labelled menu button, wire its **On Click** to `RayNeoTempleVisualizationToggle.Show(int)` and pass the membrane’s zero-based index in **Visualization Roots**. It is **4** in the included scene. For an APK, set **Default Accent Threshold** on the instance before building. Use the existing [RayNeo build guide](README.md#build-from-source) and check the view on the glasses.

The branch includes the prepared motion. A Redis replay or live publisher controls playback timing. The headset integration still needs a device check for position, visibility and temple navigation.
