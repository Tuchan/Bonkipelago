import json
import unittest
from io import BytesIO
from unittest.mock import patch
from urllib.error import HTTPError

from test.general import setup_multiworld
from Utils import Version

from .. import MegabonkWorld
from ..generation import updates


def metadata(version, **fields):
    return BytesIO(json.dumps({"world_version": version, **fields}).encode())


class TestUpdateNotice(unittest.TestCase):
    def test_two_slots_make_one_request_and_warn_once(self):
        with patch.object(MegabonkWorld, "world_version", Version(1, 0, 1)):
            with patch.object(updates, "urlopen", return_value=metadata("1.0.2")) as urlopen:
                with self.assertLogs(updates.LOGGER, "WARNING") as logs:
                    setup_multiworld([MegabonkWorld, MegabonkWorld], steps=("generate_early",))

        self.assertEqual(len(logs.records), 1)
        self.assertIn("1.0.2 is available. You have 1.0.1.", logs.output[0])
        self.assertTrue(logs.output[0].endswith("https://github.com/Tuchan/Bonkipelago/releases/latest"))
        self.assertEqual(urlopen.call_count, 1)
        self.assertEqual(urlopen.call_args.args[0].full_url, updates.APWORLD_VERSIONS_URL)
        self.assertEqual(urlopen.call_args.kwargs["timeout"], 2)

    def test_equal_older_and_incompatible_releases_are_quiet(self):
        for response in (
            metadata("1.0.1"),
            metadata("1.0.0"),
            metadata("1.0.2", minimum_ap_version="99.0.0"),
            metadata("1.0.2", maximum_ap_version="0.0.1"),
        ):
            with self.subTest(metadata=response.getvalue()), patch.object(updates, "urlopen", return_value=response):
                with self.assertNoLogs(updates.LOGGER, "WARNING"):
                    updates.warnAboutApworldUpdate(Version(1, 0, 1))

    def test_network_and_metadata_errors_are_quiet(self):
        for result in (
            TimeoutError(),
            HTTPError(updates.APWORLD_VERSIONS_URL, 404, "Not Found", {}, None),
            BytesIO(b"invalid JSON"),
            BytesIO(b"{}"),
            metadata("invalid"),
        ):
            with self.subTest(result=result), patch.object(updates, "urlopen", side_effect=[result]):
                with self.assertNoLogs(updates.LOGGER, "WARNING"):
                    updates.warnAboutApworldUpdate(Version(1, 0, 1))
