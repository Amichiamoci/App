import L from 'leaflet';
import 'leaflet/dist/leaflet.css';

/** Draws the venues listed on the page and returns the map. */
function showMap(container) {
    const map = L.map(container, { zoomControl: false });
    map.attributionControl.setPrefix('<a target="_blank" rel="noopener noreferrer" href="https://leafletjs.com/">Leaflet</a>');
    L.control.zoom({ zoomInTitle: 'Ingrandisci', zoomOutTitle: 'Riduci' }).addTo(map);

    // These values follow https://operations.osmfoundation.org/policies/tiles/.
    // The servers refuse requests without a referrer, which the pages of the app hide by default.
    L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
        attribution: '<a target="_blank" rel="noopener noreferrer" href="https://www.openstreetmap.org/copyright">© Collaboratori di OpenStreetMap</a>'
            + ' · <a target="_blank" rel="noopener noreferrer" href="https://www.openstreetmap.org/fixthemap">Segnala un errore</a>',
        maxZoom: 19,
        referrerPolicy: 'strict-origin-when-cross-origin'
    })
        .on('tileerror', () => container.classList.add('failed'))
        .addTo(map);

    map.on("popupopen", ({ popup }) => {
        const close = popup.getElement().querySelector(".leaflet-popup-close-button");
        close.title = "Chiudi";
        close.setAttribute("aria-label", "Chiudi");
    });
    const points = [];
    for (const venue of document.querySelectorAll('[data-venue][data-lat][data-lng]')) {
        const point = [Number(venue.dataset.lat), Number(venue.dataset.lng)];
        points.push(point);
        const title = document.createElement('span');
        title.textContent = venue.dataset.venue;
        L.marker(point, {
            alt: title.textContent,
            icon: L.divIcon({ className: 'venue-marker', iconSize: [19, 19] })
        }).bindPopup(title).addTo(map);
    }
    map.fitBounds(points, { padding: [24, 24], maxZoom: 15 });
    return map;
}

/** Requests the tiles only when the visitor opens the section that contains the map. */
customElements.define('venue-map', class extends HTMLElement {
    #map;

    connectedCallback() {
        this.closest('details').addEventListener('toggle', () => this.#map ??= showMap(this));
    }

    disconnectedCallback() {
        this.#map?.remove();
        this.#map = null;
    }
});
