# VERSENY

VERSENY is a Unity racing game set on Midnight Ridge, a mountain course with changing weather and road grip. Run a solo time trial, race an AI opponent, or host a private race for up to four players. The garage lets you tune the car and save your setup.

## Run locally

1. Open this folder in Unity Hub with **Unity 6000.7.1f1**. Let Unity import the assets and resolve the packages.
2. Open [MainMenu.unity](Assets/Scenes/MainMenu.unity) and press **Play**.
3. Select **Enter**, then **Single Player**, **VS AI**, or **Multiplayer**.

For a desktop build, open **File → Build Profiles**, select Windows, and use the project's enabled scene list. It includes the main menu, the race, and the scenery scenes loaded during the race.

## Keyboard controls

| Action | Key |
| --- | --- |
| Steer | A / D or Left / Right |
| Accelerate or brake | W / S or Up / Down |
| Drift | Shift |
| Toggle nitro | Space |
| Reset car | R |
| Camera or minimap | C / M |
| Pause or open the online leave menu | Esc |

Gamepad mappings are available under **Controls** in the main menu.

## Online races

In **Multiplayer**, select **Host Race** to get a private join code, or enter a code and select **Join Race**. Everyone readies up before the host starts. Online play requires internet access and a linked Unity project with Multiplayer Services enabled. See the [networking notes](Design/NETWORKING.md) for setup and test details.
