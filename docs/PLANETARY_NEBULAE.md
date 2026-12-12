# Planetary-nebula reference entries

The engine-independent deep-sky catalogue includes two nearby planetary nebulae. Rounded equatorial reference centres and representative distances place them in the same coordinate system as the other deep-sky objects:

| Object | Right ascension | Declination | Distance | Representative outer radius |
| --- | --- | --- | --- | --- |
| M57 / NGC 6720, Ring Nebula | 283.3965 degrees | +33.0287 degrees | 2,500 light years | 1 light year |
| M27 / NGC 6853, Dumbbell Nebula | 299.9011 degrees | +22.7210 degrees | 1,240 light years | 1.5 light years |

The centres are rounded from NASA's [Ring Nebula reference](https://science.nasa.gov/asset/hubble/the-ring-nebula-m57/) and [M27 reference](https://science.nasa.gov/asset/hubble/close-up-of-m27-the-dumbbell-nebula/). The M57 distance follows the more recent [Webb overview](https://science.nasa.gov/asset/webb/ring-nebula-nircam-image/); published estimates differ. Outer radii are representative visual bounds including faint material, not measured density boundaries or the radius of a single bright ring. No photographs, meshes or density reconstructions are bundled.

They retain the ordinary `Nebula` kind, so existing catalogue filters remain compatible. `Morphology` supplies the illustrative hints `PlanetaryRing` and `PlanetaryBipolar`. A renderer can use them to offer an explicitly illustrative shell or bipolar cloud; the core does not claim that a procedural internal distribution is an observed three-dimensional reconstruction. The catalogue contains placement and descriptive metadata only.

An installed DSC entry with the same stable Messier identifier replaces the built-in reference, including its position, distance, radius and orientation. Imported metadata remains authoritative; the fallback entries do not overwrite local catalogues.
