"""Pure browser option checks; no browser launch, TEST helper imports or service calls."""
import argparse
import contextlib
import io
import unittest

from browser_channel import add_browser_channel_argument


class BrowserChannelTests(unittest.TestCase):
    def setUp(self):
        self.parser = argparse.ArgumentParser()
        add_browser_channel_argument(self.parser)

    def test_historical_default_and_explicit_supported_channels(self):
        self.assertEqual('chrome', self.parser.parse_args([]).browser_channel)
        for channel in ('chrome', 'msedge'):
            with self.subTest(channel=channel):
                self.assertEqual(channel, self.parser.parse_args(['--browser-channel', channel]).browser_channel)

    def test_unsupported_channel_or_arbitrary_executable_refuses(self):
        for channel in ('chromium', 'firefox', '/tmp/browser', ''):
            with self.subTest(channel=channel), contextlib.redirect_stderr(io.StringIO()):
                with self.assertRaises(SystemExit) as error:
                    self.parser.parse_args(['--browser-channel', channel])
                self.assertEqual(2, error.exception.code)
