import importlib.util
import json
import sys
import tempfile
import threading
import types
import unittest
from pathlib import Path
from unittest import mock


REPO_ROOT = Path(__file__).resolve().parents[2]
CRAWLER_PATH = (
    REPO_ROOT / "Assets" / "Resources" / "UA-Cards" / "ua-crawler.py"
)


class FakeRequestException(Exception):
    pass


class FakeHTTPError(FakeRequestException):
    def __init__(self, status_code):
        super().__init__(f"HTTP {status_code}")
        self.response = types.SimpleNamespace(status_code=status_code)


class FakeConnectionError(FakeRequestException):
    pass


class FakeTimeout(FakeRequestException):
    pass


class FakeSession:
    def __init__(self):
        self.headers = {}
        self.cookies = {}
        self.closed = False

    def close(self):
        self.closed = True


def load_crawler():
    fake_requests = types.ModuleType("requests")
    fake_requests.RequestException = FakeRequestException
    fake_requests.HTTPError = FakeHTTPError
    fake_requests.ConnectionError = FakeConnectionError
    fake_requests.Timeout = FakeTimeout
    fake_requests.Session = FakeSession
    fake_bs4 = types.ModuleType("bs4")
    fake_bs4.BeautifulSoup = lambda text, parser: (text, parser)
    spec = importlib.util.spec_from_file_location(
        "ua_crawler_under_test",
        CRAWLER_PATH,
    )
    module = importlib.util.module_from_spec(spec)
    with mock.patch.dict(
        sys.modules,
        {"requests": fake_requests, "bs4": fake_bs4},
    ):
        spec.loader.exec_module(module)
    return module


class FakeClock:
    def __init__(self):
        self.now = 0.0
        self.sleeps = []

    def monotonic(self):
        return self.now

    def sleep(self, seconds):
        self.sleeps.append(seconds)
        self.now += seconds


class FakeResponse:
    def __init__(self, status_code):
        self.status_code = status_code
        self.encoding = None
        self.text = "<html></html>"

    def raise_for_status(self):
        if self.status_code >= 400:
            raise FakeHTTPError(self.status_code)


class ResponseSession(FakeSession):
    def __init__(self, outcomes):
        super().__init__()
        self.responses = [
            outcome
            if isinstance(outcome, BaseException)
            else FakeResponse(outcome)
            for outcome in outcomes
        ]
        self.request_count = 0

    def get(self, url, timeout):
        response = self.responses[self.request_count]
        self.request_count += 1
        if isinstance(response, BaseException):
            raise response
        return response

    def post(self, url, data, timeout):
        return self.get(url, timeout)


class RecordingExecutor:
    max_workers = None
    submitted_values = None
    completion_order = None

    def __init__(self, max_workers):
        type(self).max_workers = max_workers

    def __enter__(self):
        return self

    def __exit__(self, *args):
        return False

    def shutdown(self, wait=True, cancel_futures=False):
        pass

    def map(self, function, values):
        values = list(values)
        type(self).submitted_values = values
        type(self).completion_order = list(reversed(values))
        completed = {
            value: function(value)
            for value in type(self).completion_order
        }
        return (completed[value] for value in values)


class UaCrawlerRequestTests(unittest.TestCase):
    def setUp(self):
        self.crawler = load_crawler()

    def test_rate_limiter_allows_three_starts_then_waits_for_window(self):
        clock = FakeClock()
        limiter = self.crawler.RequestRateLimiter(
            3,
            clock=clock.monotonic,
            sleep=clock.sleep,
        )

        starts = []
        for _ in range(4):
            limiter.wait()
            starts.append(clock.now)

        self.assertEqual(starts, [0.0, 0.0, 0.0, 1.0])
        self.assertEqual(clock.sleeps, [1.0])

    def test_rate_limiter_uses_a_rolling_one_second_window(self):
        clock = FakeClock()
        limiter = self.crawler.RequestRateLimiter(
            3,
            clock=clock.monotonic,
            sleep=clock.sleep,
        )

        limiter.wait()
        clock.now = 0.4
        limiter.wait()
        clock.now = 0.8
        limiter.wait()
        limiter.wait()

        self.assertAlmostEqual(clock.now, 1.0)
        self.assertEqual(len(clock.sleeps), 1)
        self.assertAlmostEqual(clock.sleeps[0], 0.2)

    def test_transient_http_statuses_retry_with_bounded_backoff(self):
        for status_code in (429, 500, 502, 503, 504):
            with self.subTest(status_code=status_code):
                session = ResponseSession([
                    status_code,
                    status_code,
                    status_code,
                    200,
                ])
                limiter = mock.Mock()
                sleeps = []

                result = self.crawler.request_soup(
                    session,
                    "https://example.test/detail",
                    limiter=limiter,
                    sleep_func=sleeps.append,
                )

                self.assertEqual(result, ("<html></html>", "html.parser"))
                self.assertEqual(session.request_count, 4)
                self.assertEqual(sleeps, [1, 2, 4])
                self.assertEqual(limiter.wait.call_count, 4)

    def test_permanent_http_error_is_not_retried(self):
        session = ResponseSession([404])
        limiter = mock.Mock()
        sleeps = []

        with self.assertRaises(FakeHTTPError):
            self.crawler.request_soup(
                session,
                "https://example.test/missing",
                limiter=limiter,
                sleep_func=sleeps.append,
            )

        self.assertEqual(session.request_count, 1)
        self.assertEqual(sleeps, [])
        limiter.wait.assert_called_once_with()

    def test_connection_errors_and_timeouts_use_the_retry_schedule(self):
        failures = (
            FakeConnectionError("remote disconnected"),
            FakeTimeout("request timed out"),
        )
        for failure in failures:
            with self.subTest(failure=type(failure).__name__):
                session = ResponseSession([failure, failure, failure, 200])
                limiter = mock.Mock()
                sleeps = []

                result = self.crawler.request_soup(
                    session,
                    "https://example.test/detail",
                    limiter=limiter,
                    sleep_func=sleeps.append,
                )

                self.assertEqual(result, ("<html></html>", "html.parser"))
                self.assertEqual(session.request_count, 4)
                self.assertEqual(sleeps, [1, 2, 4])
                self.assertEqual(limiter.wait.call_count, 4)

    def test_other_request_errors_are_not_retried(self):
        session = ResponseSession([FakeRequestException("protocol failure")])
        limiter = mock.Mock()
        sleeps = []

        with self.assertRaisesRegex(FakeRequestException, "protocol failure"):
            self.crawler.request_soup(
                session,
                "https://example.test/detail",
                limiter=limiter,
                sleep_func=sleeps.append,
            )

        self.assertEqual(session.request_count, 1)
        self.assertEqual(sleeps, [])
        limiter.wait.assert_called_once_with()

    def test_exhausted_transient_retry_preserves_existing_output(self):
        session = ResponseSession([503, 503, 503, 503])
        limiter = mock.Mock()
        title = {"value": "retry", "name": "Retry title"}
        with tempfile.TemporaryDirectory() as directory:
            output_path = Path(directory) / "crawl.json"
            original = b"original catalog bytes"
            output_path.write_bytes(original)
            with (
                mock.patch.object(
                    self.crawler,
                    "get_title_options",
                    return_value=[title],
                ),
                mock.patch.object(
                    self.crawler,
                    "get_card_links",
                    return_value=["https://example.test/detail"],
                ),
            ):
                with self.assertRaisesRegex(
                    RuntimeError,
                    "retry.*https://example.test/detail.*HTTP 503",
                ):
                    self.crawler.crawl_ua_cards(
                        output_path,
                        session=session,
                        sleep_func=lambda seconds: None,
                        rate_limiter=limiter,
                    )

            self.assertEqual(output_path.read_bytes(), original)
            self.assertFalse(Path(str(output_path) + ".tmp").exists())
            self.assertEqual(session.request_count, 4)
            self.assertEqual(limiter.wait.call_count, 4)


class UaCrawlerTransactionTests(unittest.TestCase):
    def setUp(self):
        self.crawler = load_crawler()
        self.session = FakeSession()
        self.titles = [
            {"value": "before", "name": "Early title"},
            {"value": "first", "name": "コードギアス 反逆のルルーシュ"},
            {"value": "second", "name": "ヱヴァンゲリヲン新劇場版"},
        ]

    def test_success_writes_once_after_all_titles_and_returns_sorted_cards(self):
        links = {
            "before": ["before-detail"],
            "first": ["first-detail"],
            "second": ["second-detail"],
        }
        cards = {
            "before-detail": {"CardId": "MM/TEST-0", "ImageUrl": "https://x/0"},
            "first-detail": {"CardId": "ZZ/TEST-2", "ImageUrl": "https://x/2"},
            "second-detail": {"CardId": "AA/TEST-1", "ImageUrl": "https://x/1"},
        }
        with tempfile.TemporaryDirectory() as directory:
            output_path = Path(directory) / "crawl.json"
            with (
                mock.patch.object(
                    self.crawler,
                    "get_title_options",
                    return_value=self.titles,
                ),
                mock.patch.object(
                    self.crawler,
                    "get_card_links",
                    side_effect=lambda session, title, **kwargs: links[
                        title["value"]
                    ],
                ) as get_links,
                mock.patch.object(
                    self.crawler,
                    "request_soup",
                    side_effect=lambda session, url, **kwargs: {"url": url},
                ),
                mock.patch.object(
                    self.crawler,
                    "parse_card",
                    side_effect=lambda soup, series: cards[soup["url"]].copy(),
                ),
                mock.patch.object(
                    self.crawler,
                    "save_cards",
                    wraps=self.crawler.save_cards,
                ) as save_cards,
            ):
                result = self.crawler.crawl_ua_cards(
                    output_path,
                    session=self.session,
                    sleep_func=lambda seconds: None,
                )

            saved = json.loads(output_path.read_text(encoding="utf-8"))
            self.assertEqual(
                [card["CardId"] for card in result],
                ["AA/TEST-1", "MM/TEST-0", "ZZ/TEST-2"],
            )
            self.assertEqual(
                [call.args[1]["value"] for call in get_links.call_args_list],
                ["before", "first", "second"],
            )
            self.assertEqual(saved, result)
            self.assertEqual(save_cards.call_count, 1)
            self.assertEqual(
                Path(save_cards.call_args.args[1]),
                Path(str(output_path) + ".tmp"),
            )
            self.assertFalse(Path(str(output_path) + ".tmp").exists())

    def test_detail_executor_uses_four_workers_and_official_link_order(self):
        title = {"value": "ordered", "name": "Ordered title"}
        links = ["detail-1", "detail-2", "detail-3"]
        cards = {
            "detail-1": {"CardId": "CC/3", "ImageUrl": "https://x/3"},
            "detail-2": {"CardId": "AA/1", "ImageUrl": "https://x/1"},
            "detail-3": {"CardId": "BB/2", "ImageUrl": "https://x/2"},
        }
        with tempfile.TemporaryDirectory() as directory:
            output_path = Path(directory) / "crawl.json"
            with (
                mock.patch.object(
                    self.crawler,
                    "ThreadPoolExecutor",
                    RecordingExecutor,
                    create=True,
                ),
                mock.patch.object(
                    self.crawler,
                    "get_title_options",
                    return_value=[title],
                ),
                mock.patch.object(
                    self.crawler,
                    "get_card_links",
                    return_value=links,
                ),
                mock.patch.object(
                    self.crawler,
                    "request_soup",
                    side_effect=lambda session, url, **kwargs: {"url": url},
                ),
                mock.patch.object(
                    self.crawler,
                    "parse_card",
                    side_effect=lambda soup, series: cards[soup["url"]].copy(),
                ),
            ):
                result = self.crawler.crawl_ua_cards(
                    output_path,
                    session=self.session,
                    sleep_func=lambda seconds: None,
                )

        self.assertEqual(RecordingExecutor.max_workers, 4)
        self.assertEqual(RecordingExecutor.submitted_values, links)
        self.assertEqual(RecordingExecutor.completion_order, list(reversed(links)))
        self.assertEqual(
            [card["CardId"] for card in result],
            ["AA/1", "BB/2", "CC/3"],
        )

    def test_production_workers_use_isolated_configured_sessions(self):
        title = {"value": "sessions", "name": "Session title"}
        links = [f"detail-{index}" for index in range(4)]
        created_sessions = []

        def create_session():
            session = FakeSession()
            if not created_sessions:
                session.cookies["origin"] = "seed-cookie"
            created_sessions.append(session)
            return session

        barrier = threading.Barrier(4)
        detail_sessions = []
        detail_lock = threading.Lock()

        def fetch_detail(session, url, **kwargs):
            with detail_lock:
                detail_sessions.append(session)
            barrier.wait(timeout=2)
            return {"url": url}

        with tempfile.TemporaryDirectory() as directory:
            output_path = Path(directory) / "crawl.json"
            with (
                mock.patch.object(
                    self.crawler.requests,
                    "Session",
                    side_effect=create_session,
                ),
                mock.patch.object(
                    self.crawler,
                    "get_title_options",
                    return_value=[title],
                ),
                mock.patch.object(
                    self.crawler,
                    "get_card_links",
                    return_value=links,
                ),
                mock.patch.object(
                    self.crawler,
                    "request_soup",
                    side_effect=fetch_detail,
                ),
                mock.patch.object(
                    self.crawler,
                    "parse_card",
                    side_effect=lambda soup, series: {
                        "CardId": soup["url"],
                        "ImageUrl": f"https://x/{soup['url']}",
                    },
                ),
            ):
                self.crawler.crawl_ua_cards(
                    output_path,
                    sleep_func=lambda seconds: None,
                )

        self.assertEqual(len(created_sessions), 5)
        self.assertEqual(len({id(session) for session in detail_sessions}), 4)
        for worker_session in detail_sessions:
            self.assertEqual(worker_session.cookies["origin"], "seed-cookie")
            self.assertIn("User-Agent", worker_session.headers)
            self.assertEqual(worker_session.headers["Referer"], self.crawler.BASE_URL)
            self.assertTrue(worker_session.closed)
        self.assertTrue(created_sessions[0].closed)

    def test_each_failure_stage_preserves_target_and_never_saves(self):
        stages = ("title-list", "card-list", "detail", "parse", "interrupt")
        for stage in stages:
            with self.subTest(stage=stage), tempfile.TemporaryDirectory() as directory:
                output_path = Path(directory) / "crawl.json"
                original = b"original catalog bytes"
                output_path.write_bytes(original)

                title_effect = (
                    RuntimeError("title-list failed")
                    if stage == "title-list"
                    else self.titles
                )
                link_effect = (
                    RuntimeError("card-list failed")
                    if stage == "card-list"
                    else ["detail-url"]
                )
                if stage == "detail":
                    detail_effect = RuntimeError("detail failed")
                elif stage == "interrupt":
                    detail_effect = KeyboardInterrupt()
                else:
                    detail_effect = {"url": "detail-url"}
                parse_effect = (
                    None
                    if stage == "parse"
                    else {"CardId": "AA/TEST-1", "ImageUrl": "https://x/1"}
                )

                with (
                    mock.patch.object(
                        self.crawler,
                        "get_title_options",
                        side_effect=title_effect
                        if isinstance(title_effect, Exception)
                        else None,
                        return_value=None
                        if isinstance(title_effect, Exception)
                        else title_effect,
                    ) as get_titles,
                    mock.patch.object(
                        self.crawler,
                        "get_card_links",
                        side_effect=link_effect
                        if isinstance(link_effect, Exception)
                        else None,
                        return_value=None
                        if isinstance(link_effect, Exception)
                        else link_effect,
                    ) as get_links,
                    mock.patch.object(
                        self.crawler,
                        "request_soup",
                        side_effect=detail_effect
                        if isinstance(detail_effect, BaseException)
                        else None,
                        return_value=None
                        if isinstance(detail_effect, BaseException)
                        else detail_effect,
                    ) as request_soup,
                    mock.patch.object(
                        self.crawler,
                        "parse_card",
                        return_value=parse_effect,
                    ) as parse_card,
                    mock.patch.object(self.crawler, "save_cards") as save_cards,
                ):
                    if stage == "interrupt":
                        context = self.assertRaises(KeyboardInterrupt)
                    else:
                        first_title = self.titles[0]["value"]
                        expected = {
                            "title-list": "title-list failed",
                            "card-list": f"{first_title}.*card-list failed",
                            "detail": f"{first_title}.*detail-url.*detail failed",
                            "parse": f"{first_title}.*detail-url.*could not be parsed",
                        }[stage]
                        context = self.assertRaisesRegex(RuntimeError, expected)
                    with context:
                        self.crawler.crawl_ua_cards(
                            output_path,
                            session=self.session,
                            sleep_func=lambda seconds: None,
                        )

                self.assertEqual(output_path.read_bytes(), original)
                save_cards.assert_not_called()
                self.assertFalse(Path(str(output_path) + ".tmp").exists())
                get_titles.assert_called_once()
                self.assertEqual(get_titles.call_args.args, (self.session,))
                limiter = get_titles.call_args.kwargs["limiter"]
                self.assertIsInstance(
                    limiter,
                    self.crawler.RequestRateLimiter,
                )
                self.assertIn("sleep_func", get_titles.call_args.kwargs)
                if stage != "title-list":
                    get_links.assert_called_once()
                    self.assertEqual(
                        get_links.call_args.args,
                        (self.session, self.titles[0]),
                    )
                    self.assertIs(
                        get_links.call_args.kwargs["limiter"],
                        limiter,
                    )
                    self.assertIn("sleep_func", get_links.call_args.kwargs)
                if stage not in {"title-list", "card-list"}:
                    request_soup.assert_called_once()
                    self.assertEqual(
                        request_soup.call_args.args,
                        (self.session, "detail-url"),
                    )
                    self.assertIsInstance(
                        request_soup.call_args.kwargs["limiter"],
                        self.crawler.RequestRateLimiter,
                    )
                    self.assertIs(
                        request_soup.call_args.kwargs["limiter"],
                        limiter,
                    )
                    self.assertIn("sleep_func", request_soup.call_args.kwargs)
                if stage == "parse":
                    parse_card.assert_called_once_with(
                        {"url": "detail-url"},
                        self.titles[0]["name"],
                    )

    def test_cli_requires_an_explicit_output_path(self):
        with self.assertRaises(SystemExit) as error:
            self.crawler.main([])

        self.assertEqual(error.exception.code, 2)

    def test_formal_catalog_output_is_rejected_before_crawling(self):
        with mock.patch.object(
            self.crawler,
            "get_title_options",
            side_effect=AssertionError("crawler must not start"),
        ):
            for filename in ("ua_cards_cloud.json", "ua_cards_unity.json"):
                with self.subTest(filename=filename):
                    with self.assertRaisesRegex(ValueError, "formal catalog"):
                        self.crawler.crawl_ua_cards(
                            CRAWLER_PATH.parent / filename,
                            session=self.session,
                            sleep_func=lambda seconds: None,
                        )


if __name__ == "__main__":
    unittest.main()
