"""
Yerel CLIP görsel embedding API — sentence-transformers/clip-ViT-B-32 (512 boyut).
Çalıştırma: uvicorn main:app --host 127.0.0.1 --port 8000
"""

from contextlib import asynccontextmanager
import io
import os
from typing import Optional

import numpy as np
from fastapi import FastAPI, Header, HTTPException, Request
from fastapi.middleware.cors import CORSMiddleware
from PIL import Image
from sentence_transformers import SentenceTransformer

MODEL_NAME = "sentence-transformers/clip-ViT-B-32"
EXPECTED_DIM = 512
MAX_BYTES = 5 * 1024 * 1024
EMBED_KEY = os.environ.get("EMBED_KEY", "ozgun-local-embed-key")
CLIP_HOST = os.environ.get("CLIP_HOST", "127.0.0.1")
CLIP_PORT = int(os.environ.get("CLIP_PORT", "8000"))
CLIP_CORS_ORIGINS = [
    origin.strip()
    for origin in os.environ.get(
        "CLIP_CORS_ORIGINS",
        "http://localhost:5173,http://127.0.0.1:5173,http://localhost:5103",
    ).split(",")
    if origin.strip()
]

_model: Optional[SentenceTransformer] = None


@asynccontextmanager
async def lifespan(app: FastAPI):
    global _model
    _model = SentenceTransformer(MODEL_NAME)
    yield


app = FastAPI(title="CLIP Embedding Service", lifespan=lifespan)
app.add_middleware(
    CORSMiddleware,
    allow_origins=CLIP_CORS_ORIGINS,
    allow_credentials=True,
    allow_methods=["GET", "POST"],
    allow_headers=["*"],
)


def require_embed_key(x_embed_key: Optional[str]) -> None:
    if not x_embed_key or x_embed_key != EMBED_KEY:
        raise HTTPException(status_code=401, detail="Embedding anahtarı geçersiz.")


@app.get("/health")
async def health():
    return {"status": "ok", "model": MODEL_NAME, "dim": EXPECTED_DIM}


@app.post("/embed")
async def embed(request: Request, x_embed_key: Optional[str] = Header(default=None)):
    """
    Ham görsel baytlarını gövdede kabul eder (Content-Type: image/jpeg vb. veya application/octet-stream).
    Yanıt: {"embedding": [512 float]}
    """
    require_embed_key(x_embed_key)

    if _model is None:
        raise HTTPException(status_code=503, detail="Model yüklenmedi.")

    raw = await request.body()
    if not raw:
        raise HTTPException(status_code=400, detail="Boş gövde.")
    if len(raw) > MAX_BYTES:
        raise HTTPException(status_code=413, detail="Görsel en fazla 5 MB olabilir.")

    try:
        img = Image.open(io.BytesIO(raw)).convert("RGB")
    except Exception:
        raise HTTPException(status_code=400, detail="Geçersiz görsel baytları.")

    vec = _model.encode(img, normalize_embeddings=True)
    arr = np.asarray(vec, dtype=np.float32).reshape(-1)

    if arr.size != EXPECTED_DIM:
        raise HTTPException(
            status_code=500,
            detail=f"Beklenen boyut {EXPECTED_DIM}, gelen {arr.size}",
        )

    return {"embedding": arr.tolist()}


if __name__ == "__main__":
    import uvicorn

    uvicorn.run("main:app", host=CLIP_HOST, port=CLIP_PORT, reload=False)
