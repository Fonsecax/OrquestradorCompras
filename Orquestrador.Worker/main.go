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
	// Em desenvolvimento, carrega .env; em containers, usa as variáveis injetadas pelo Compose.
	_ = godotenv.Load()

	connStr := os.Getenv("DATABASE_URL")
	if connStr == "" {
		log.Fatal("Erro: Variável DATABASE_URL não foi encontrada.")
	}

	db, err := sql.Open("postgres", connStr)
	if err != nil {
		log.Fatalf("Erro ao abrir conexão: %v\n", err)
	}
	defer db.Close()

	err = db.Ping()
	if err != nil {
		log.Fatalf("Erro ao pingar o banco de dados: %v\n", err)
	}

	fmt.Println("Worker conectado ao PostgreSql com sucesso.")
	fmt.Println("Iniciando a esteira de rastreio!")

	ticker := time.NewTicker(10 * time.Second)
	defer ticker.Stop()

	for t := range ticker.C {
		fmt.Printf("[%s] Buscando pacotes pendentes de atualização...\n", t.Format("15:04:05"))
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
		log.Printf("Erro na iteração das linhas: %v\n", err)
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
		updateQuery := `
			UPDATE "Pacotes"
			SET "StatusAtual" = $1,
			    "HistoricoBruto" = COALESCE("HistoricoBruto"::jsonb, '[]'::jsonb) || $2::jsonb
			WHERE "Id" = $3
		`

		_, err := db.Exec(updateQuery, novoStatus, string(eventoJSON), p.Id)
		if err != nil {
			log.Printf("      Ã¢ÂÅ’ Erro ao atualizar %s: %v\n", p.CodigoRastreio, err)
		} else {
			fmt.Printf("      ✅ Pacote %s avançou para: [%s]\n", p.CodigoRastreio, novoStatus)
		}
	}
	fmt.Println(strings.Repeat("-", 40))
}

func simularProximoPasso(statusAtual string) (string, string) {
	switch statusAtual {
	case "Aguardando Postagem":
		return "Objeto Postado", "Agência dos Correios - RJ"
	case "Objeto Postado":
		return "Em Trânsito", "Centro de Tratamento - SP"
	case "Em Trânsito":
		return "Saiu para Entrega", "Unidade de Distribuição Local"
	case "Saiu para Entrega":
		return "Entregue", "Endereço do Destinatário"
	default:
		return "Em Trânsito", "Sistema de Roteamento"
	}
}
