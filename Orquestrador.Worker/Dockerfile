# Etapa de Build
FROM golang:1.25.4-alpine AS builder
WORKDIR /app
COPY go.mod go.sum* ./
RUN go mod download
COPY . .
RUN go build -o worker main.go

# Etapa de Execução (Final)
FROM alpine:latest
WORKDIR /app
COPY --from=builder /app/worker .
RUN addgroup -S app && adduser -S app -G app
RUN mkdir -p /app/state && chown -R app:app /app/state
USER app
ENTRYPOINT ["./worker"]
