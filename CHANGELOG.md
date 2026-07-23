# Changelog

## 1.0.2

- Updated the required r2modman dependency identifier to `Zincon-DSPAddPlanet_moooooon_patch-3.0.15`.
- Raised the in-game minimum DSPAddPlanet dependency version to 3.0.15.

## 1.0.1

- Renamed the public Mod and package to `mooooooon`.
- Declared DSPAddPlanet-moon^2-patch 3.0.14 as a required r2modman dependency.
- Added the GitHub repository URL to the package metadata.

## 1.0.0

- Added deterministic recursive moon generation to the default universe generator.
- Added depth probabilities of 60%, 36%, 21.6%, 12.96%, and continued ×0.6 scaling.
- Allowed gas giants to become satellites.
- Added protected sibling-orbit spacing for satellites with children and gas-giant satellites.
- Set third-level satellite radius to 160 and fourth-level-or-deeper radius to 80.
- Integrated with DSPAddPlanet-moon^2-patch recursive pose updates.
