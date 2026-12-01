import { AutoModel, AutoProcessor, RawImage, env } from '@huggingface/transformers';

env.allowLocalModels = false;
env.backends.onnx.wasm.numThreads = 1;
const modelId = 'h143N/birefnet-lite-512-chunked';
const revision = 'd0b0c299a1d10b0a57b04d0f1f6088d5c0d6ebf2';
let resources;
self.onmessage = async ({ data: file }) => {
  try {
    self.postMessage({ status: 'progress', message: 'Đang tải công cụ xóa nền. Lần đầu có thể mất vài phút…' });
    const image = await RawImage.fromBlob(file);
    if (image.width > 4096 || image.height > 4096) throw new Error('Mỗi chiều ảnh tối đa 4096 pixel.');
    resources ??= Promise.all([
      AutoModel.from_pretrained(modelId, { revision, dtype: 'fp32', device: 'wasm' }),
      AutoProcessor.from_pretrained(modelId, { revision }),
    ]).catch(error => { resources = null; throw error; });
    const [model, processor] = await resources;
    self.postMessage({ status: 'progress', message: 'Đang tách sản phẩm khỏi nền…' });
    const { pixel_values } = await processor(image);
    const { output_image } = await model({ input_image: pixel_values });
    const mask = await RawImage.fromTensor(output_image[0].sigmoid().mul(255).to('uint8')).resize(image.width, image.height);
    image.rgba();
    if (!mask.data.some(value => value > 127)) {
      throw new Error('Không nhận diện được sản phẩm. Hãy chọn ảnh chụp sản phẩm rõ hơn hoặc giữ ảnh gốc.');
    }
    for (let i = 0; i < mask.width * mask.height; i++) image.data[i * 4 + 3] = Math.round(image.data[i * 4 + 3] * mask.data[i] / 255);
    const blob = await image.toBlob('image/png');
    if (blob.size > 5 * 1024 * 1024) throw new Error('Ảnh PNG sau xóa nền vượt 5 MB. Hãy chọn ảnh nhỏ hơn.');
    self.postMessage({ status: 'done', blob });
  } catch (error) {
    console.error('Background removal failed:', error);
    self.postMessage({ status: 'error', message: error.message?.includes('4096') || error.message?.includes('5 MB') || error.message?.startsWith('Không nhận diện') ? error.message : 'Không xóa nền được. Kiểm tra kết nối hoặc thử ảnh nhỏ hơn. Bạn vẫn có thể dùng ảnh gốc.' });
  }
};
