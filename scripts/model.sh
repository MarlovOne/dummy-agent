#!/bin/bash

docker run \
    --rm \
    -it \
    --gpus all \
    -p 8080:8080 \
    -v "/home/lmark/models:/models" \
    ghcr.io/ggml-org/llama.cpp:server-cuda \
        -m /models/qwen2.5-7b-instruct-q4_k_m-00001-of-00002.gguf \
        -c 4096 \
        --host 0.0.0.0 \
        --port 8080
