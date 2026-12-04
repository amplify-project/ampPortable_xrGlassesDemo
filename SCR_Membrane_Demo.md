# SCR membrane comparison

The membrane is a separate view in the RayNeo scene. The **left** shows a scripted ripple. The **right** shows motion generated ahead of time by PIA. Both react to the same skin conductance response (SCR) frequency reading. Unity reads `scr_frequency_z` from the selected sensor, changes the outline continuously and plays both accents together at the selected threshold.

## Build the headset APK

1. Open this branch with Unity **2022.3.36f1**. Follow the [RayNeo build guide](README.md#build-from-source) for Android setup. Select **Android** and keep `Assets/Scenes/ampPortable_xrGlassesDemo.unity` as the only enabled build scene.
2. To install alongside the regular viewer, set **Product Name** to `AMPLIFY SCR Membrane` and **Android Package Name** to `com.tus.rayneo.xrscore.membrane` in Player Settings. The test build uses the scene’s default accent threshold of zero.
3. In **Build Settings**, select **Development Build**, clear **Build App Bundle**, then choose **Build** and save `AMPLIFY_SCR_Membrane.apk`. The branch includes the prepared motion asset.

## Test on RayNeo

1. Start the synthetic replay using the Redis and Python commands in [Run it in the Unity Editor](#run-it-in-the-unity-editor). Start the feed before launching the app so Unity can discover `DEMO-SCR`.
2. Connect the glasses with a USB data cable, enable USB debugging and accept the authorisation prompt on the glasses. Use the RayNeo serial from `adb devices -l`. With ADB on your PATH, run the following from the folder containing the APK. Use the filename of the APK you are installing. [RayNeo installation guide](README.md#install-on-rayneo-x3-pro)

   ```powershell
   adb devices -l
   $rayNeo = "PASTE_THE_RAYNEO_SERIAL_HERE"
   adb -s $rayNeo install -r ".\AMPLIFY_SCR_Membrane.apk"
   adb -s $rayNeo reverse tcp:16379 tcp:16379
   ```

3. Keep USB connected and open **AMPLIFY SCR Membrane**. Enter host `127.0.0.1` and port `16379`, then confirm. For a wireless test, put the glasses and Redis computer on the same Wi-Fi and enter the computer’s LAN address and the port of a network-reachable Redis broker. [USB reverse forwarding](https://developer.android.com/develop/ui/views/layout/webapps/access-local-server)
4. From the original score board, tap the right temple four times to reach the membrane. Check whether both panels are comfortably in view, whether the rim movement and inner accent are distinguishable at a glance against the room, and whether one more tap returns to the score board.

The view cycle and both thresholds were verified in Unity Game view. The debug-signed ARM64 development APK was built from `5f8c907`. The placement, readability and switching checks are for the headset session.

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
