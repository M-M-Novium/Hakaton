"""HTTP servis analizatora.

Rute:
- GET /health          -> {status, version, catalog_keys}
- POST /analyze        -> multipart `file` (PDF); rezultat prema contracts/schemas/analysis-result.schema.json

Greške su application/problem+json sa poljem `code` (`unsupported_file`, `file_too_large`, `unreadable_file`,
`invalid_request`), isti kodovi koje API vraća WebApp-u (contracts/staff-api.md). Servis ne zove spoljne
servise i ne prima podatke korisnika, samo prazne obrasce.
"""

from __future__ import annotations

import logging
from contextlib import asynccontextmanager

from fastapi import FastAPI, Request, Response, UploadFile
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse
from starlette.concurrency import run_in_threadpool

from .analysis import analyze
from .catalog import Catalog, load_catalog
from .config import ANALYZER_VERSION, Settings
from .models import AnalysisResult, HealthResponse
from .pdf_input import InputError, check_pdf_bytes, file_too_large, open_pdf

log = logging.getLogger("tapni.analyzer")

PROBLEM_JSON = "application/problem+json"


def problem(status: int, code: str, title: str, detail: str | None = None) -> JSONResponse:
    body = {"type": "about:blank", "title": title, "status": status, "code": code}
    if detail:
        body["detail"] = detail
    return JSONResponse(body, status_code=status, media_type=PROBLEM_JSON)


def create_app(settings: Settings | None = None, catalog: Catalog | None = None) -> FastAPI:
    settings = settings or Settings.from_env()
    # Neispravan katalog zaustavlja pokretanje uz poruku koja imenuje sporni ključ.
    catalog = catalog or load_catalog(settings.catalog_dir)

    @asynccontextmanager
    async def lifespan(_: FastAPI):
        log.info("Analizator %s, katalog: %d ključeva", ANALYZER_VERSION, len(catalog.profile_keys))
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
    async def analyze_form(file: UploadFile, response: Response):
        limit = settings.max_upload_bytes
        if file.size is not None and file.size > limit:
            raise file_too_large(limit)
        data = await file.read(limit + 1)
        check_pdf_bytes(data, limit)

        candidates: list[str] = []

        def work() -> AnalysisResult:
            pdf = open_pdf(data)
            try:
                return analyze(pdf, catalog, file.filename, semantic_candidates=candidates)
            finally:
                pdf.close()

        result = await run_in_threadpool(work)
        if candidates:
            response.headers["X-TapNi-Semantic-Candidates"] = ",".join(candidates)
        return result

    return app


def app_factory() -> FastAPI:
    """Ulaz za `uvicorn --factory app.main:app_factory`: podešavanja iz okruženja."""
    logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(name)s: %(message)s")
    return create_app()
