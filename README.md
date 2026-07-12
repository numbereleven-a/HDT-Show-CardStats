# ShowCardStats

ShowCardStats helps you read a Battlegrounds minion's attack and health when the numbers overlap on the Hearthstone board.

ShowCardStats is a plugin for [Hearthstone Deck Tracker](https://github.com/HearthSim/Hearthstone-Deck-Tracker) that shows large Battlegrounds minion stats in a separate movable overlay.

It is intended for the Windows version of HDT.

![ShowCardStats in game](images/screenshot_game.PNG)

![ShowCardStats options](images/screenshot_option_1.41.PNG)

## Features

* Shows a selected Battlegrounds minion in a separate overlay
* Shows the full attack and health values under the card portrait
* Supports large numbers up to `2,147,483,647`
* Works with friendly and opponent minions when HDT has the minion data
* Movable overlay
* Auto-close timer
* Overlay opacity setting
* Background opacity setting
* Overlay size setting
* Configurable activation mouse button and modifier key
* Optional compact mode without the card image
* Right-click by default; use the selected activation shortcut on the displayed overlay to close it manually

## How to use

Right-click a minion on the Battlegrounds board.

The default activation shortcut is right-click. You can change it in the plugin settings.

ShowCardStats will open a small overlay with:

* the minion portrait, unless compact mode is enabled
* attack
* health

To close the overlay immediately, use the selected activation shortcut on the displayed overlay.

## Why portraits are used instead of full card images

ShowCardStats uses the card data and images that HDT can safely provide to plugins.

In some Battlegrounds situations, the full card image is not available to the plugin right away. HDT may still be loading it, or the image may only be available through HDT UI systems that are not exposed as stable plugin data.

Portraits are more reliable for this plugin. They load consistently and avoid blank cards or a permanent `Loading` placeholder.

This is not a ShowCardStats bug. It is a limitation of what HDT can safely and reliably expose to plugins. Forcing full card images would require unreliable workarounds and could make the overlay slower or less stable.

## Why Last 5 Warbands is not supported

The `Last 5 Warbands` screen is different from a live Battlegrounds match.

During a live match, HDT has game entities for minions on the board. These entities include data such as attack, health, card id, and board position.

In `Last 5 Warbands`, HDT does not expose the same live board entities to plugins. The plugin cannot reliably know which card was clicked or what the exact attack and health values are from that menu.

ShowCardStats does not use memory reading, game process injection, OCR, or screenshot parsing. Those methods would be fragile and could show wrong numbers.

Because of that, `Last 5 Warbands` is currently not supported.

## Configuration

Open:

`Options -> Tracker -> Plugins -> ShowCardStats -> Settings`

Available settings:

* Auto-close time
* Overlay opacity
* Background opacity
* Overlay size
* Activation mouse button
* Activation modifier key
* Hide card image
* Reset overlay position

You can move the overlay by dragging it.

## Installation

Download the latest release from:

https://github.com/numbereleven-a/HDT-Show-CardStats/releases/latest

Then install it using one of the standard HDT plugin methods.

### Drag and drop

1. Open `Options -> Tracker -> Plugins`
2. Drag the downloaded `.zip` or `.dll` into the plugins window
3. Restart HDT
4. Enable `ShowCardStats`

### Manual install

1. Extract the release archive into `%appdata%\HearthstoneDeckTracker\Plugins`
2. Restart HDT
3. Enable `ShowCardStats` in `Options -> Tracker -> Plugins`

If the plugin does not appear, right-click `ShowCardStats.dll`, open `Properties`, and click `Unblock`.

## Download

[![GitHub Latest](https://img.shields.io/github/v/release/numbereleven-a/HDT-Show-CardStats)](https://github.com/numbereleven-a/HDT-Show-CardStats/releases/latest)
[![GitHub Downloads](https://img.shields.io/github/downloads/numbereleven-a/HDT-Show-CardStats/total)](https://github.com/numbereleven-a/HDT-Show-CardStats/releases)
