"""HTTP servis analizatora.

Rute:
- GET /health          -> {status, version, catalog_keys}
- POST /analyze        -> multipart `file` (PDF); rezultat prema contracts/schemas/analysis-result.schema.json
- POST /fill           -> multipart `file` (prazan obrazac) i `request` (contracts/schemas/fill-request.schema.json);
                          popunjen PDF za štampu

Greške su application/problem+json sa poljem `code` (`unsupported_file`, `file_too_large`, `unreadable_file`,
`invalid_request`, a za /fill i `field_missing_in_template`, `fill_failed`). Servis ne zove spoljne servise.
Podatke korisnika prima samo /fill: drži ih u memoriji dok traje zahtev i ne upisuje ih u log
(contracts/analyzer-api.md, „Pravila za /fill“).
"""

from __future__ import annotations

import logging
import time
from contextlib import asynccontextmanager

from fastapi import FastAPI, Request, UploadFile
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse, Response
from starlette.concurrency import run_in_threadpool

from .analysis import analyze
from .catalog import Catalog, load_catalog
from .config import ANALYZER_VERSION, Settings
from .fill import FieldMissing, fill_document, invalid_request, parse_request
from .fonts import FontNotFound, find_font
from .models import AnalysisResult, HealthResponse
from .pdf_input import InputError, check_pdf_bytes, file_too_large, open_pdf, unreadable_file

log = logging.getLogger("tapni.analyzer")

PROBLEM_JSON = "application/problem+json"
# deo `request` je JSON sa mapiranjem (najviše 500 polja) i vrednostima; 2 MB je daleko iznad toga
MAX_FILL_REQUEST_BYTES = 2 * 1024 * 1024


def problem(status: int, code: str, title: str, detail: str | None = None, **extra) -> JSONResponse:
    body = {"type": "about:blank", "title": title, "status": status, "code": code}
    if detail:
        body["detail"] = detail
    body.update(extra)
    return JSONResponse(body, status_code=status, media_type=PROBLEM_JSON)


def create_app(settings: Settings | None = None, catalog: Catalog | None = None) -> FastAPI:
    settings = settings or Settings.from_env()
    # Neispravan katalog zaustavlja pokretanje uz poruku koja imenuje sporni ključ.
    catalog = catalog or load_catalog(settings.catalog_dir)

    @asynccontextmanager
    async def lifespan(_: FastAPI):
        log.info("Analizator %s, katalog: %d ključeva", ANALYZER_VERSION, len(catalog.profile_keys))
        try:
            log.info("Font za popunjavanje: %s (%s)", find_font(settings.fill_font).name, find_font(settings.fill_font).path)
        except FontNotFound as ex:
            log.warning("%s /fill će vraćati fill_failed.", ex)
        yield

    app = FastAPI(title="TapNi analizator", version=ANALYZER_VERSION, lifespan=lifespan, docs_url=None, redoc_url=None)
    app.state.settings = settings
    app.state.catalog = catalog

    @app.exception_handler(InputError)
    async def _input_error(_: Request, ex: InputError):
        return problem(ex.status, ex.code, ex.title, ex.detail)

    @app.exception_handler(RequestValidationError)
    async def _validation_error(_: Request, ex: RequestValidationError):
        return problem(400, "invalid_request", "Neispravan zahtev", "Zahtev mora da sadrži fajl u polju 'file'.")

    @app.exception_handler(Exception)
    async def _unexpected(_: Request, ex: Exception):
        log.exception("Neočekivana greška u analizatoru")
        return problem(500, "analyzer_error", "Greška analizatora", "Analiza nije uspela.")

    @app.get("/health", response_model=HealthResponse)
    async def health() -> HealthResponse:
        return HealthResponse(status="healthy", version=ANALYZER_VERSION, catalog_keys=len(catalog.profile_keys))

    @app.post("/analyze", response_model=AnalysisResult, response_model_exclude_unset=True)
    async def analyze_form(file: UploadFile):
        limit = settings.max_upload_bytes
        if file.size is not None and file.size > limit:
            raise file_too_large(limit)
        data = await file.read(limit + 1)
        check_pdf_bytes(data, limit)

        def work() -> AnalysisResult:
            pdf = open_pdf(data)
            try:
                return analyze(pdf, catalog, file.filename)
            finally:
                pdf.close()

        return await run_in_threadpool(work)

    @app.post("/fill", response_class=Response)
    async def fill(request: Request):
        started = time.monotonic()
        limit = settings.max_upload_bytes
        try:
            form = await request.form(max_files=2, max_fields=2, max_part_size=MAX_FILL_REQUEST_BYTES)
        except Exception:
            raise invalid_request("Zahtev mora biti multipart/form-data sa delovima 'file' i 'request'.") from None
        try:
            upload = form.get("file")
            raw_request = form.get("request")
            if upload is None or isinstance(upload, str) or raw_request is None:
                raise invalid_request("Zahtev mora da sadrži delove 'file' (PDF) i 'request' (JSON).")
            if not isinstance(raw_request, str):  # `request` poslat kao fajl
                raw_request = await raw_request.read(MAX_FILL_REQUEST_BYTES + 1)
            if len(raw_request) > MAX_FILL_REQUEST_BYTES:
                raise invalid_request("Deo 'request' je prevelik.")
            fill_request = parse_request(raw_request)
            data = await upload.read(limit + 1)
        finally:
            await form.close()
        if len(data) > limit:
            raise invalid_request("Obrazac je veći od dozvoljenog.")
        try:
            check_pdf_bytes(data, limit)
        except InputError:
            raise unreadable_file("Obrazac nije PDF.") from None

        def work() -> bytes:
            font = find_font(settings.fill_font)
            pdf = open_pdf(data)
            try:
                return fill_document(pdf, fill_request, font)
            finally:
                pdf.close()

        name, count = fill_request.document_name, len(fill_request.values)
        try:
            body = await run_in_threadpool(work)
        except InputError as ex:
            log.info("Popunjavanje '%s' nije uspelo: %s", name, ex.code)
            raise
        except FieldMissing as ex:
            log.info("Popunjavanje '%s' nije uspelo: field_missing_in_template, polje %s (%s)", name, ex.field_id, ex.reason)
            return problem(
                422,
                "field_missing_in_template",
                "Polje ne postoji u obrascu",
                f"Mapiranje upućuje na mesto kog nema u obrascu (polje {ex.field_id}: {ex.reason}).",
                field_id=ex.field_id,
            )
        except FontNotFound as ex:
            log.error("Popunjavanje '%s' nije uspelo: %s", name, ex)
            return problem(500, "fill_failed", "Popunjavanje nije uspelo", "Analizator nema font za popunjavanje.")
        except Exception as ex:
            # Samo vrsta greške: poruka i trag mogu da nose delove vrednosti.
            log.error("Popunjavanje '%s' nije uspelo: fill_failed (%s)", name, type(ex).__name__)
            return problem(500, "fill_failed", "Popunjavanje nije uspelo", "Dokument nije mogao da se popuni.")
        log.info("Popunjen dokument '%s': %d polja, %.0f ms", name, count, (time.monotonic() - started) * 1000)
        return Response(
            content=body,
            media_type="application/pdf",
            headers={"Cache-Control": "no-store", "Content-Disposition": 'inline; filename="dokument.pdf"'},
        )

    return app


def app_factory() -> FastAPI:
    """Ulaz za `uvicorn --factory app.main:app_factory`: podešavanja iz okruženja."""
    logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(name)s: %(message)s")
    return create_app()
