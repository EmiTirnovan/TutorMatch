# TutorMatch AI Runtime Container (Ollama + automatic model preload + optional Bearer-token nginx guard)
# Supports both private Standard ACA Environments (direct internal ingress) and Express ACA Environments
# (HTTPS with mandatory Authorization: Bearer <OLLAMA_API_KEY> protection).
FROM ollama/ollama:latest

RUN apt-get update \
    && apt-get install -y --no-install-recommends nginx-light \
    && rm -rf /var/lib/apt/lists/* /etc/nginx/sites-enabled/default

ENV OLLAMA_HOST=0.0.0.0:11434 \
    OLLAMA_MODELS=/root/.ollama/models \
    OLLAMA_KEEP_ALIVE=30m \
    OLLAMA_MAX_LOADED_MODELS=2 \
    OLLAMA_NUM_PARALLEL=2 \
    OLLAMA_PRELOAD_MODELS="bge-m3 qwen3:4b-instruct"

COPY infra/ollama/entrypoint.sh /usr/local/bin/tutormatch-ollama-entrypoint.sh

# Normalize CRLF line endings in case the image is built from a Windows checkout
RUN sed -i 's/\r$//' /usr/local/bin/tutormatch-ollama-entrypoint.sh \
    && chmod +x /usr/local/bin/tutormatch-ollama-entrypoint.sh

EXPOSE 11434

ENTRYPOINT ["/usr/local/bin/tutormatch-ollama-entrypoint.sh"]
