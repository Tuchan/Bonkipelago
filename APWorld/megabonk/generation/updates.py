import json
import logging
from http.client import HTTPException
from urllib.request import Request, urlopen

from Utils import Version, tuplize_version, version_tuple

APWORLD_VERSIONS_URL = "https://bonkipelago.tuchan.fun/apworld-versions.json"
LOGGER = logging.getLogger("Megabonk")


def warnAboutApworldUpdate(installedVersion: Version) -> None:
    if installedVersion == (0, 0, 0):
        return

    try:
        request = Request(APWORLD_VERSIONS_URL, headers={"User-Agent": "Bonkipelago-APWorld"})
        with urlopen(request, timeout=2) as response:
            metadata = json.load(response)

        latestVersion = tuplize_version(metadata["world_version"])
        if latestVersion <= installedVersion:
            return

        minimum = metadata.get("minimum_ap_version")
        maximum = metadata.get("maximum_ap_version")
        if ((minimum and version_tuple < tuplize_version(minimum))
                or (maximum and version_tuple > tuplize_version(maximum))):
            return
    except (AttributeError, HTTPException, KeyError, OSError, TypeError, ValueError) as error:
        LOGGER.debug("Could not check for a Megabonk APWorld update: %s", error)
        return

    LOGGER.warning(
        "Megabonk APWorld %s is available. You have %s. Download it from the latest release at "
        "https://github.com/Tuchan/Bonkipelago/releases/latest",
        latestVersion.as_simple_string(), installedVersion.as_simple_string(),
    )
