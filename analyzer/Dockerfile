# TapNi analizator. Build kontekst je koren repoa (zbog catalog/):
#   docker build -f analyzer/Dockerfile -t tapni-analyzer .
FROM python:3.12-slim

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1 \
    PIP_NO_CACHE_DIR=1 \
    PIP_DISABLE_PIP_VERSION_CHECK=1 \
    TAPNI_CATALOG_DIR=/app/catalog

WORKDIR /app/analyzer

# Font za popunjavanje (/fill): Liberation Serif ima iste mere kao Times New Roman i ćirilicu (SIL OFL).
# Times New Roman ima licencu Microsoft-a i ne ide u sliku; drugi font se zadaje kroz TAPNI_FILL_FONT.
RUN apt-get update \
    && apt-get install -y --no-install-recommends fonts-liberation \
    && rm -rf /var/lib/apt/lists/*

# Zavisnosti pre koda, da izmena koda ne poništava keš sloja sa paketima.
COPY analyzer/pyproject.toml ./
RUN python - <<'EOF' > /tmp/requirements.txt
import tomllib
print("\n".join(tomllib.load(open("pyproject.toml", "rb"))["project"]["dependencies"]))
EOF
RUN pip install -r /tmp/requirements.txt && rm /tmp/requirements.txt

COPY catalog/ /app/catalog/
COPY analyzer/app/ ./app/

RUN useradd --system --uid 10001 --no-create-home analyzer
USER analyzer

EXPOSE 8000
HEALTHCHECK --interval=10s --timeout=3s --start-period=10s --retries=3 \
    CMD ["python", "-c", "import urllib.request,sys; sys.exit(0 if urllib.request.urlopen('http://127.0.0.1:8000/health', timeout=2).status == 200 else 1)"]

CMD ["uvicorn", "--factory", "app.main:app_factory", "--host", "0.0.0.0", "--port", "8000", "--no-server-header"]
