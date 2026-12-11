# ShowCardStats

[**Русская версия**](README.ru.md)

> [!IMPORTANT]
> **Hearthstone Deck Tracker (HDT) ended official plugin support on November 30, 2026.**
>
> Because HDT 1.61+ no longer loads plugins on its own, this plugin now works together with **[HDT-Plugin-Loader](https://github.com/numbereleven-a/HDT-Plugin-Loader)** (portable launcher for Windows x64, no admin rights required).
>
> [Download HDT-Plugin-Loader](https://github.com/numbereleven-a/HDT-Plugin-Loader/releases/latest) · [Read HearthSim's official announcement](https://help.hearthsim.net/en/articles/18470784-what-s-changing-about-plugins-in-hdt)

ShowCardStats displays the exact attack and health of Battlegrounds minions when Hearthstone abbreviates large values, such as `4.9K`.

Hearthstone now condenses minion stats with four digits or more to keep the board readable. This prevents overlapping numbers, but the exact values are no longer visible directly on the board.

ShowCardStats is a plugin for [Hearthstone Deck Tracker](https://github.com/HearthSim/Hearthstone-Deck-Tracker) that shows the full, unabridged values in separate movable overlays. It can display a selected minion or automatically track the strongest minion on your board with MVP Card.

It is intended for the Windows version of HDT.

![ShowCardStats in game](images/screenshot_game.PNG)

![ShowCardStats options](images/screenshot_option20.jpg)

## Features

* Shows the exact, unabridged attack and health values of Battlegrounds minions
* Shows a selected minion in a separate movable overlay
* Supports exact values up to `2,147,483,647`
* Works with friendly and opponent minions when HDT has the minion data
* Movable overlay
* Auto-close timer
* Overlay opacity setting
* Background opacity setting
* Overlay size setting
* Configurable activation mouse button and modifier key
* Optional compact mode without the card image
* Right-click by default; use the selected activation shortcut on the displayed overlay to close it manually
* Optional MVP Card overlay for automatically showing the strongest minion on your board
* MVP selection by highest attack, highest health, or combined stats
* Automatic, manual, and optional combat MVP updates
* Separate appearance and position settings for the selected-card and MVP overlays

## How to use

Right-click a minion on the Battlegrounds board.

The default activation shortcut is right-click. You can change it in the plugin settings.

ShowCardStats will open a small overlay with:

* the minion portrait, unless compact mode is enabled
* attack
* health

To close the overlay immediately, use the selected activation shortcut on the displayed overlay.

## MVP Card

MVP Card is a separate optional overlay that automatically shows the strongest minion on your board. It can be used together with the selected-card overlay, or on its own when the selected-card overlay is disabled.

Choose how the strongest minion is selected:

* highest attack
* highest health
* highest combined attack and health

MVP Card can refresh automatically at the start of a turn and on a configurable timer. Use the activation shortcut on the MVP overlay to scan the board and refresh it immediately.

Combat updates are optional. When enabled, ShowCardStats remembers the highest stats seen during the fight so that damage and minion deaths do not replace the best result with a weaker one.

The MVP overlay has its own opacity, background opacity, size, card image, position, position lock, and change-animation settings. You can also require a minimum selected stat before an MVP is shown.

![MVP Card overlay](images/mvp_animation_4.gif)

## Card image loading

ShowCardStats displays the correct portrait first so the overlay can open quickly and reliably.

It then requests the full Battlegrounds card image through HDT's card image loader, which is also used by HDT features such as Card Types. When the full image becomes available, it automatically replaces the portrait.

If the full image is not available immediately, ShowCardStats makes a limited number of background attempts and checks HDT's shared image cache. This means an image loaded later by HDT can also appear in the overlay.

If no full card image is available, the correct portrait remains visible as a fallback.

## Why Last 5 Warbands is not supported

The `Last 5 Warbands` screen is different from a live Battlegrounds match.

During a live match, HDT has game entities for minions on the board. These entities include data such as attack, health, card id, and board position.

In `Last 5 Warbands`, HDT does not expose the same live board entities to plugins. The plugin cannot reliably know which card was clicked or what the exact attack and health values are from that menu.

ShowCardStats does not use memory reading, game process injection, OCR, or screenshot parsing. Those methods would be fragile and could show wrong numbers.

Because of that, `Last 5 Warbands` is currently not supported.

## Configuration

Open:

`PLUGINS -> Show Card Stats -> Options` (or `PLUGINS -> Manage Plugins... -> ShowCardStats -> Settings`)

General settings include:

* Auto-close time
* Overlay opacity
* Background opacity
* Overlay size
* Activation mouse button
* Activation modifier key
* Hide card image
* Enable or disable the selected-card overlay
* Lock overlay positions

MVP Card settings include:

* Enable or disable the MVP overlay
* Selection mode
* Automatic refresh interval
* Optional updates during combat
* Minimum stat requirement
* MVP label visibility
* MVP change animation
* Independent overlay opacity, background opacity, size, and card image settings
* Reset MVP position

You can move unlocked overlays by dragging them.

Overlays automatically hide while another application is active or Hearthstone is minimized.

## Running the regression tests

Build `ShowCardStats.Tests` in Release with `HDT_PATH` pointing to the HDT runtime directory. Set `HDT_TEST_PATH` to the same directory and run the generated console EXE. The tests exercise plugin state and WPF load/unload as well as pure logic. Keep the configured activation mouse button released during the interaction test.

## Installation (HDT 1.61+)

Because official plugin support was removed from Hearthstone Deck Tracker on November 30, 2026, install and run this plugin together with **[HDT-Plugin-Loader](https://github.com/numbereleven-a/HDT-Plugin-Loader)**:

1. Download the latest `ShowCardStats` archive from:
   https://github.com/numbereleven-a/HDT-Show-CardStats/releases/latest
2. Extract `ShowCardStats.dll` into `%appdata%\HearthstoneDeckTracker\Plugins` (create the `Plugins` folder if it does not exist).
3. Download and extract **[HDT-Plugin-Loader](https://github.com/numbereleven-a/HDT-Plugin-Loader/releases/latest)** into any convenient folder.
4. Launch HDT via `HDT-Plugin-Loader.exe` and configure the plugin from the **`PLUGINS`** menu in HDT's top bar.

If the plugin does not appear, right-click `ShowCardStats.dll`, open `Properties`, and click `Unblock`.

## Download

[![GitHub Latest](https://img.shields.io/github/v/release/numbereleven-a/HDT-Show-CardStats)](https://github.com/numbereleven-a/HDT-Show-CardStats/releases/latest)
[![GitHub Downloads](https://img.shields.io/github/downloads/numbereleven-a/HDT-Show-CardStats/total)](https://github.com/numbereleven-a/HDT-Show-CardStats/releases)

## ☕ Support development

If you find this project useful, you can support its continued development.

- **Boosty** — [boosty.to/numbereleven](https://boosty.to/numbereleven)
- **Telegram Wallet** — USDT on the TON network

![TON wallet QR code](.github/assets/TON.png)

~~~
UQCPR4mSZ_FgQ54Ng-0pHg8ZuBA3OtPQFccw9CKCyFGWBPFU
~~~

Thank you for your support!
