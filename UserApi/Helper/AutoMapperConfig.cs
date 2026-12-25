using AutoMapper;
using UserApi.Core.Models;

namespace UserApi.Helper
{
    public class ContactProfile : Profile
    {
        public ContactProfile()
        {
            CreateMap<Contact, ContactDto>()
                .ForMember(
                    destination => destination.DestinationCardNumber,
                    options => options.MapFrom(source =>
                        source.DestinationCardBin + "******" + source.DestinationCardLastFour));
        }
    }
}
