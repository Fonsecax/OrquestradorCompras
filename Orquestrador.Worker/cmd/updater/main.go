package main

import (
	"database/sql"
	"encoding/json"
	"fmt"
	"log"
	"os"
	"strings"
	"time"

	"github.com/joho/godotenv"
	_ "github.com/lib/pq"
)

func main() {
	// Tenta carregar o .env caso esteja rodando local, mas ignora se falhar
	// (no Docker ou Azure, as variÃ¡veis jÃ¡ virÃ£o do ambiente)
	godotenv.Load()

	connStr := os.Getenv("DATABASE_URL")
	if connStr == "" {
		log.Fatal("Erro: VariÃ¡vel DATABASE_URL nÃ£o foi encontrada no ambiente.")
	}

	// A mÃ¡gica da conexÃ£o simplificada para a nuvem (com sslmode=require implÃ­cito na URL)
	db, err := sql.Open("postgres", connStr)
	if err != nil {
		log.Fatalf("Erro ao abrir conexÃ£o: %v\n", err)
	}
	defer db.Close()

	err = db.Ping()
	if err != nil {
		log.Fatalf("Erro ao pingar o banco de dados na nuvem: %v\n", err)
	}

	fmt.Println("Updater conectado ao PostgreSQL (Neon) com sucesso.")
	fmt.Println("Iniciando a esteira de atualizaÃ§Ã£o de rastreios!")

	// Ticker para rodar a cada 10 segundos
	ticker := time.NewTicker(10 * time.Second)
	defer ticker.Stop()

	for t := range ticker.C {
		fmt.Printf("[%s] Buscando pacotes pendentes de atualizaÃ§Ã£o...\n", t.Format("15:04:05"))
		processarPacotes(db)
	}
}

type Pacote struct {
	Id             string
	CodigoRastreio string
	StatusAtual    string
}

type Evento struct {
	Data   string `json:"data"`
	Status string `json:"status"`
	Local  string `json:"local"`
}

func processarPacotes(db *sql.DB) {
	query := `
        SELECT "Id", "CodigoRastreio", "StatusAtual" 
        FROM "Pacotes" 
        WHERE "StatusAtual" != 'Entregue'
    `

	rows, err := db.Query(query)
	if err != nil {
		log.Printf("Erro ao buscar pacotes: %v\n", err)
		return
	}
	defer rows.Close()

	var pacotesPendentes []Pacote

	for rows.Next() {
		var p Pacote
		if err := rows.Scan(&p.Id, &p.CodigoRastreio, &p.StatusAtual); err != nil {
			log.Printf("Erro ao ler linha: %v\n", err)
			continue
		}
		pacotesPendentes = append(pacotesPendentes, p)
	}

	if err := rows.Err(); err != nil {
		log.Printf("Erro na iteraÃ§Ã£o das linhas: %v\n", err)
		return
	}

	if len(pacotesPendentes) == 0 {
		fmt.Println("   -> Nenhum pacote pendente no momento.")
		fmt.Println(strings.Repeat("-", 40))
		return
	}

	fmt.Printf("   -> Atualizando %d pacote(s)...\n", len(pacotesPendentes))

	for _, p := range pacotesPendentes {
		novoStatus, local := simularProximoPasso(p.StatusAtual)

		novoEvento := Evento{
			Data:   time.Now().Format(time.RFC3339), // Formato ISO 8601
			Status: novoStatus,
			Local:  local,
		}

		eventoJSON, _ := json.Marshal([]Evento{novoEvento})

		// A atualizaÃ§Ã£o usando JSONB para adicionar o evento na array
		updateQuery := `
            UPDATE "Pacotes"
            SET "StatusAtual" = $1,
                "HistoricoBruto" = COALESCE("HistoricoBruto"::jsonb, '[]'::jsonb) || $2::jsonb
            WHERE "Id" = $3
        `

		_, err := db.Exec(updateQuery, novoStatus, string(eventoJSON), p.Id)
		if err != nil {
			log.Printf("      âŒ Erro ao atualizar %s: %v\n", p.CodigoRastreio, err)
		} else {
			fmt.Printf("      âœ… Pacote %s avanÃ§ou para: [%s]\n", p.CodigoRastreio, novoStatus)
		}
	}
	fmt.Println(strings.Repeat("-", 40))
}

func simularProximoPasso(statusAtual string) (string, string) {
	switch statusAtual {
	case "Aguardando Postagem":
		return "Objeto Postado", "AgÃªncia dos Correios - RJ"
	case "Objeto Postado":
		return "Em TrÃ¢nsito", "Centro de Tratamento - SP"
	case "Em TrÃ¢nsito":
		return "Saiu para Entrega", "Unidade de DistribuiÃ§Ã£o Local"
	case "Saiu para Entrega":
		return "Entregue", "EndereÃ§o do DestinatÃ¡rio"
	default:
		return "Em TrÃ¢nsito", "Sistema de Roteamento"
	}
}
