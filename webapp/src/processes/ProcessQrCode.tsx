import { QRCodeSVG } from 'qrcode.react'

const defaultSizePx = 224

/** The permanent process QR code. It encodes exactly the server's qr_text, nothing added. */
export function ProcessQrCode({ qrText, processName, sizePx = defaultSizePx }: { qrText: string; processName: string; sizePx?: number }) {
  return (
    <QRCodeSVG
      value={qrText}
      size={sizePx}
      level="M"
      marginSize={4}
      title={`QR kod procesa ${processName}`}
      role="img"
      aria-label={`QR kod procesa ${processName}`}
    />
  )
}
