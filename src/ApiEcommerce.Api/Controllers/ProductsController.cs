using System.Drawing;
using ApiEcommerce.Api.Models;
using ApiEcommerce.Api.Models.Dtos;
using ApiEcommerce.Api.Repository.IRepository;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ApiEcommerce.Api.Constants;
using Asp.Versioning;

namespace ApiEcommerce.Api.Controllers
{
	[Route("api/v{version:apiVersion}/[controller]")]
	[ApiController]
	[Authorize(Roles = "Admin")]
	[ApiVersionNeutral]
	public class ProductsController : ControllerBase
	{
		private readonly IProductRepository _productRepository;
		private readonly ICategoryRepository _categoryRepository;
		private readonly IMapper _mapper;

		public ProductsController(IProductRepository productRepository, ICategoryRepository categoryRepository, IMapper mapper)
		{
			_productRepository = productRepository;
			_categoryRepository = categoryRepository;
			_mapper = mapper;
		}

		[AllowAnonymous]
		[HttpGet]
		[ResponseCache(CacheProfileName = CacheProfiles.Default20)]
		[ProducesResponseType(StatusCodes.Status403Forbidden)]
		[ProducesResponseType(StatusCodes.Status200OK)]
		public IActionResult GetProducts()
		{
			var products = _productRepository.GetProducts();
			var productsDto = _mapper.Map<List<ProductDto>>(products);
			return Ok(productsDto);
		}

		[AllowAnonymous]
		[HttpGet("{productId:int}", Name = "GetProduct")]
		[ResponseCache(CacheProfileName = CacheProfiles.Default10)]
		[ProducesResponseType(StatusCodes.Status403Forbidden)]
		[ProducesResponseType(StatusCodes.Status400BadRequest)]
		[ProducesResponseType(StatusCodes.Status404NotFound)]
		[ProducesResponseType(StatusCodes.Status200OK)]
		public IActionResult GetProduct(int productId)
		{
			if (productId <= 0)
			{
				return BadRequest("The product id must be greater than 0");
			}

			var product = _productRepository.GetProduct(productId);
			if (product == null)
			{
				return NotFound($"The product with id {productId} doesn't exist");
			}

			var productDto = _mapper.Map<ProductDto>(product);
			return Ok(productDto);
		}

		[HttpPost]
		[ProducesResponseType(StatusCodes.Status403Forbidden)]
		[ProducesResponseType(StatusCodes.Status400BadRequest)]
		[ProducesResponseType(StatusCodes.Status401Unauthorized)]
		[ProducesResponseType(StatusCodes.Status201Created)]
		[ProducesResponseType(StatusCodes.Status500InternalServerError)]
		[Consumes("multipart/form-data")]
		public IActionResult CreateProduct([FromForm] CreateProductDto createProductDto)
		{
			if (createProductDto == null)
			{
				return BadRequest(ModelState);
			}

			if (_productRepository.ProductExists(createProductDto.Name))
			{
				ModelState.AddModelError("CustomError", "The product already exists");
				return BadRequest(ModelState);
			}

			if (!_categoryRepository.CategoryExists(createProductDto.CategoryId))
			{
				ModelState.AddModelError("CustomError", $"The category with id {createProductDto.CategoryId} doesn't exist");
				return BadRequest(ModelState);
			}

			var product = _mapper.Map<Product>(createProductDto);

			// Upload image
			if (createProductDto.Image != null)
			{
				UploadProductImage(createProductDto.Image, product);
			}
			else
			{
				product.ImgUrl = "https://placehold.co/300x300";
			}

			if (!_productRepository.CreateProduct(product))
			{
				ModelState.AddModelError("CustomError", $"Something went wrong saving {product.Name}");
				return StatusCode(500, ModelState);
			}

			var createdProduct = _productRepository.GetProduct(product.ProductId);
			var productDto = _mapper.Map<ProductDto>(createdProduct);

			return CreatedAtRoute("GetProduct", new { productId = product.ProductId }, productDto);
		}

		[AllowAnonymous]
		[HttpGet("searchProductByCategory/{categoryId:int}", Name = "GetProductsForCategory")]
		[ProducesResponseType(StatusCodes.Status403Forbidden)]
		[ProducesResponseType(StatusCodes.Status400BadRequest)]
		[ProducesResponseType(StatusCodes.Status404NotFound)]
		[ProducesResponseType(StatusCodes.Status200OK)]
		public IActionResult GetProductsForCategory(int categoryId)
		{
			var products = _productRepository.GetProductsForCategory(categoryId);
			if (products.Count == 0)
			{
				return NotFound($"No products found for category {categoryId}");
			}

			var productsDto = _mapper.Map<List<ProductDto>>(products);
			return Ok(productsDto);
		}

		[AllowAnonymous]
		[HttpGet("searchProductByNameDescription/{searchTerm}", Name = "SearchProducts")]
		[ProducesResponseType(StatusCodes.Status403Forbidden)]
		[ProducesResponseType(StatusCodes.Status400BadRequest)]
		[ProducesResponseType(StatusCodes.Status404NotFound)]
		[ProducesResponseType(StatusCodes.Status200OK)]
		public IActionResult SearchProducts(string searchTerm)
		{
			var products = _productRepository.SearchProducts(searchTerm);
			if (products.Count == 0)
			{
				return NotFound($"The products with that description or name '{searchTerm}' don't exist");
			}

			var productsDto = _mapper.Map<List<ProductDto>>(products);
			return Ok(productsDto);
		}

		[HttpPatch("buyProduct/{name}/{quantity:int}", Name = "BuyProduct")]
		[ProducesResponseType(StatusCodes.Status403Forbidden)]
		[ProducesResponseType(StatusCodes.Status400BadRequest)]
		[ProducesResponseType(StatusCodes.Status404NotFound)]
		[ProducesResponseType(StatusCodes.Status200OK)]
		public IActionResult BuyProduct(string name, int quantity)
		{
			if (string.IsNullOrWhiteSpace(name) || quantity <= 0)
			{
				return BadRequest("Name or quantity is not valid");
			}

			var foundProduct = _productRepository.ProductExists(name);
			if (!foundProduct)
			{
				return NotFound($"The product {name} doesn't exist");
			}

			if (!_productRepository.BuyProduct(name, quantity))
			{
				ModelState.AddModelError("CustomError", $"Something went wrong while purchasing '{name}', or the requested quantity exceeds the available stock");
				return BadRequest(ModelState);
			}

			var units = quantity == 1 ? "unit" : "units";
			return Ok($"You bought {quantity} {units} of product '{name}'");
		}

		[HttpPut("{productId:int}", Name = "UpdateProduct")]
		[ProducesResponseType(StatusCodes.Status403Forbidden)]
		[ProducesResponseType(StatusCodes.Status400BadRequest)]
		[ProducesResponseType(StatusCodes.Status401Unauthorized)]
		[ProducesResponseType(StatusCodes.Status404NotFound)]
		[ProducesResponseType(StatusCodes.Status204NoContent)]
		[ProducesResponseType(StatusCodes.Status500InternalServerError)]

		[Consumes("multipart/form-data")]
		public IActionResult UpdateProduct(int productId, [FromForm] UpdateProductDto updateProductDto)
		{
			if (updateProductDto == null)
			{
				return BadRequest(ModelState);
			}

			var product = _productRepository.GetProduct(productId);
			if (product == null)
			{
				return NotFound($"The product with id {productId} doesn't exist");
			}

			if (!_categoryRepository.CategoryExists(updateProductDto.CategoryId))
			{
				ModelState.AddModelError("CustomError", $"The category with id {updateProductDto.CategoryId} doesn't exist");
				return BadRequest(ModelState);
			}

			var nameChanged = !string.Equals(product.Name.Trim(), updateProductDto.Name.Trim(), StringComparison.OrdinalIgnoreCase);
			if (nameChanged && _productRepository.ProductExists(updateProductDto.Name))
			{
				ModelState.AddModelError("CustomError", $"A product named '{updateProductDto.Name}' already exists");
				return BadRequest(ModelState);
			}

			_mapper.Map(updateProductDto, product);

			// Upload image
			if (updateProductDto.Image != null)
			{
				UploadProductImage(updateProductDto.Image, product);
			}

			if (!_productRepository.UpdateProduct(product))
			{
				ModelState.AddModelError("CustomError", $"Something went wrong while updating {product.Name}");
				return StatusCode(500, ModelState);
			}
			return NoContent();
		}

		[HttpDelete("{productId:int}", Name = "DeleteProduct")]
		[ProducesResponseType(StatusCodes.Status403Forbidden)]
		[ProducesResponseType(StatusCodes.Status400BadRequest)]
		[ProducesResponseType(StatusCodes.Status404NotFound)]
		[ProducesResponseType(StatusCodes.Status204NoContent)]
		public IActionResult DeleteProduct(int productId)
		{
			if (productId <= 0)
			{
				return BadRequest("The product id must be greater than 0");
			}

			var product = _productRepository.GetProduct(productId);
			if (product == null)
			{
				return NotFound($"The product with id {productId} doesn't exist");
			}

			if (!_productRepository.DeleteProduct(product))
			{
				ModelState.AddModelError("CustomError", $"Something went wrong while deleting {product.Name}");
				return StatusCode(500, ModelState);
			}

			return NoContent();
		}

		private void UploadProductImage(IFormFile image, Product product)
		{
			string fileName = product.ProductId + Guid.NewGuid().ToString() + Path.GetExtension(image.FileName);
			var imagesFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "ProductsImages");
			if (!Directory.Exists(imagesFolder))
			{
				Directory.CreateDirectory(imagesFolder);
			}
			var filePath = Path.Combine(imagesFolder, fileName);
			FileInfo file = new FileInfo(filePath);
			if (file.Exists)
			{
				file.Delete();
			}
			using var fileStream = new FileStream(filePath, FileMode.Create);
			image.CopyTo(fileStream);
			var baseUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host.Value}{HttpContext.Request.PathBase.Value}";
			product.ImgUrl = $"{baseUrl}/ProductsImages/{fileName}";
			product.ImgUrlLocal = filePath;
		}
	}
}
