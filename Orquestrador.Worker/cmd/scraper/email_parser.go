package main

import "regexp"

type EmailClassification string

const (
	EmailOrder    EmailClassification = "Pedido"
	EmailPayment  EmailClassification = "Pagamento"
	EmailShipping EmailClassification = "Envio"
	EmailDelivery EmailClassification = "Entrega"
	EmailUnknown  EmailClassification = "Desconhecida"
)

var trackingCodePattern = regexp.MustCompile(`(?i)\b[A-Z]{2}[0-9]{9}[A-Z]{2}\b`)

func ExtractTrackingCode(text string) string {
	match := trackingCodePattern.FindString(text)
	return match
}

func ClassifyEmail(subject, snippet, sender string) EmailClassification {
	content := subject + " " + snippet + " " + sender
	patterns := []struct {
		class   EmailClassification
		pattern *regexp.Regexp
	}{
		{EmailDelivery, regexp.MustCompile(`(?i)entregue|entrega realizada|saiu para entrega`)},
		{EmailShipping, regexp.MustCompile(`(?i)enviado|enviada|rastreio|rastreamento|postado`)},
		{EmailPayment, regexp.MustCompile(`(?i)pagamento aprovado|pagamento confirmado|nota fiscal`)},
		{EmailOrder, regexp.MustCompile(`(?i)pedido confirmado|compra aprovada|obrigado pela compra`)},
	}
	for _, candidate := range patterns {
		if candidate.pattern.MatchString(content) {
			return candidate.class
		}
	}
	return EmailUnknown
}
