## ShowCardStats 2.8

* Fixed disabled plugin unload overwriting saved settings with defaults.
* Fixed the `Show/Hide` menu toggle failing to hide overlays while HDT is focused and flashing outside Battlegrounds.
* Fixed right-click activation when Windows mouse buttons are swapped.
* Fixed transformed minions displaying their previous card name and art.
* Fixed MVP combat peak memory being cleared while adjusting the minimum threshold.
* Improved card image loading to prefer cached full card art immediately and retry after temporary download failures.
* Hid overlay windows from `Alt+Tab` and avoided redundant settings writes when overlay position has not changed.
* Improved update check cancellation, backup preservation on settings save, and card name refresh on language changes.
