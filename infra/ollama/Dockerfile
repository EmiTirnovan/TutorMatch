# TutorMatch AI Runtime Container (Ollama + automatic model preload for bge-m3 & qwen3:4b-instruct)
# Deployed as an internal-only Azure Container App backed by an Azure Files mount at /root/.ollama.
FROM ollama/ollama:latest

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
