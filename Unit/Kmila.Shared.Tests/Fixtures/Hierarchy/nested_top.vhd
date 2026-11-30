library ieee;
use ieee.std_logic_1164.all;

-- reg_pair at W => 16: two 16-bit registers (32 flip-flops), not its default 2 x 4.
entity nested_top is
  port (
    clk    : in  std_logic;
    d0, d1 : in  std_logic_vector(15 downto 0);
    q0, q1 : out std_logic_vector(15 downto 0)
  );
end entity nested_top;

architecture struct of nested_top is
begin
  u : entity work.reg_pair generic map ( W => 16 ) port map ( clk => clk, d0 => d0, d1 => d1, q0 => q0, q1 => q1 );
end architecture struct;
