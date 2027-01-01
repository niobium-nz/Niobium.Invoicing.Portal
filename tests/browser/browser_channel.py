"""Explicit supported browser selection for the separately scoped TEST helpers."""


def add_browser_channel_argument(parser):
    parser.add_argument(
        '--browser-channel',
        choices=('chrome', 'msedge'),
        default='chrome',
        help='Use an installed supported browser (default: chrome; Microsoft Edge: msedge).',
    )
