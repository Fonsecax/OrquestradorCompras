package main

import (
	"encoding/base64"
	"net/mail"
	"regexp"
	"strings"

	"google.golang.org/api/gmail/v1"
)

type EmailClassification string

const (
	EmailOrder    EmailClassification = "Pedido"
	EmailPayment  EmailClassification = "Pagamento"
	EmailShipping EmailClassification = "Envio"
	EmailDelivery EmailClassification = "Entrega"
	EmailUnknown  EmailClassification = "Desconhecida"
)

var (
	trackingCodePattern = regexp.MustCompile(`(?i)\b[A-Z]{2}[0-9]{9}[A-Z]{2}\b`)
	htmlTagPattern      = regexp.MustCompile(`(?s)<[^>]+>`)
	whitespacePattern   = regexp.MustCompile(`\s+`)
)

func ExtractTrackingCode(text string) string {
	match := trackingCodePattern.FindString(text)
	return strings.ToUpper(match)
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

// ParseStoreName extrai um nome legível de loja do cabeçalho From.
func ParseStoreName(sender string) string {
	trimmed := strings.TrimSpace(sender)
	if trimmed == "" {
		return "Não identificada"
	}
	if addr, err := mail.ParseAddress(trimmed); err == nil {
		if name := strings.TrimSpace(addr.Name); name != "" {
			return truncateRunes(name, 120)
		}
		trimmed = addr.Address
	}
	if at := strings.LastIndex(trimmed, "@"); at > 0 {
		trimmed = trimmed[:at]
	}
	trimmed = strings.Trim(trimmed, "<> ")
	if trimmed == "" {
		return "Não identificada"
	}
	return truncateRunes(trimmed, 120)
}

// ExtractBodyText percorre as partes MIME e devolve texto simples (sem HTML),
// porque muitas lojas colocam o código de rastreio apenas no corpo do e-mail.
func ExtractBodyText(payload *gmail.MessagePart) string {
	if payload == nil {
		return ""
	}
	var builder strings.Builder
	appendPartText(&builder, payload)
	text := htmlTagPattern.ReplaceAllString(builder.String(), " ")
	text = whitespacePattern.ReplaceAllString(text, " ")
	return strings.TrimSpace(text)
}

func appendPartText(builder *strings.Builder, part *gmail.MessagePart) {
	if part == nil || builder.Len() > 20000 {
		return
	}
	mimeType := strings.ToLower(part.MimeType)
	if (mimeType == "text/plain" || mimeType == "text/html" || mimeType == "") && part.Body != nil && part.Body.Data != "" {
		if decoded, err := decodeGmailBody(part.Body.Data); err == nil {
			builder.WriteString(decoded)
			builder.WriteString(" ")
		}
	}
	for _, child := range part.Parts {
		appendPartText(builder, child)
	}
}

func decodeGmailBody(data string) (string, error) {
	decoded, err := base64.RawURLEncoding.DecodeString(strings.TrimRight(data, "="))
	if err != nil {
		decoded, err = base64.URLEncoding.DecodeString(data)
		if err != nil {
			return "", err
		}
	}
	return string(decoded), nil
}

func truncateRunes(value string, max int) string {
	runes := []rune(value)
	if len(runes) <= max {
		return value
	}
	return string(runes[:max])
}
