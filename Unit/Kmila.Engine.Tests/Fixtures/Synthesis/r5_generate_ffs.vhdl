-- R5: four generated 2-bit registers are 8 flip-flops.
library ieee;
use ieee.std_logic_1164.all;

entity r5_generate_ffs is
  port (clk : in std_logic; d : in std_logic_vector(7 downto 0); q : out std_logic_vector(7 downto 0));
end entity;

architecture rtl of r5_generate_ffs is
begin
  g : for i in 0 to 3 generate
    process (clk)
    begin
      if rising_edge(clk) then
        q(2*i+1 downto 2*i) <= d(2*i+1 downto 2*i);
      end if;
    end process;
  end generate;
end architecture;
