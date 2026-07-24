# Etapa de Build
FROM golang:1.22-alpine AS builder
WORKDIR /app
COPY go.mod go.sum* ./
RUN go mod download
COPY . .
RUN go build -o worker main.go

# Etapa de Execução (Final)
FROM alpine:latest
WORKDIR /app
COPY --from=builder /app/worker .
# Copiamos o .env por segurança, mas o Compose vai sobrescrever os valores
COPY .env . 
ENTRYPOINT ["./worker"]