## ShowCardStats 2.7

* Stopped background card image cache polling after retries or when an overlay is hidden.
* Prevented the selected-card overlay from auto-closing while dragging it.
* Aligned board slot sorting with Hearthstone Deck Tracker's overlay target order (`ZONE_POSITION`).
* Reduced redundant UI dispatcher calls during update polling.